using System.Buffers.Text;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace Panda.Server;

public static class PandaServer
{
    private const string JoinPolicy = "join";
    private const string CreatePolicy = "create";
    private const int IdLength = 32;
    private const int HashLength = 43;
    private const int MaxKeyBytes = 512;
    private const int MaxAnswerBytes = 1024;
    private const int MaxTokenLength = 100;
    private const string BearerPrefix = "Bearer ";

    public static WebApplication Create(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        configure?.Invoke(builder);

        var section = builder.Configuration.GetSection(ServerOptions.SectionName);
        var options = section.Get<ServerOptions>() ?? new ServerOptions();

        builder.Services.Configure<ServerOptions>(section);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ServerStore>();
        builder.Services.AddSingleton<ChangeSignal>();
        builder.Services.AddHostedService<InviteCleaner>();
        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                context => Window(context, options.RequestsPerMinute, TimeSpan.FromMinutes(1)));
            limiter.AddPolicy(JoinPolicy, context => Window(context, options.JoinsPerMinute, TimeSpan.FromMinutes(1)));
            limiter.AddPolicy(CreatePolicy, context => Window(context, options.HouseholdsPerHour, TimeSpan.FromHours(1)));
        });

        var app = builder.Build();
        app.Services.GetRequiredService<ServerStore>().Initialize();

        if (options.TrustProxy)
        {
            var forwarded = new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            };
            forwarded.KnownIPNetworks.Clear();
            forwarded.KnownProxies.Clear();
            app.UseForwardedHeaders(forwarded);
            app.Use((context, next) =>
            {
                context.Connection.RemoteIpAddress = ClientAddress.Resolve(
                    context.Connection.RemoteIpAddress, context.Request.Headers[ClientAddress.CloudflareHeader]);
                return next(context);
            });
        }

        app.UseRateLimiter();
        Map(app);
        return app;
    }

    private static void Map(WebApplication app)
    {
        var version = typeof(PandaServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0";
        app.MapGet("/", () => Results.Text($"Panda {version}"));

        var api = app.MapGroup("/v1");

        api.MapPost("/households", CreateHouseholdAsync).RequireRateLimiting(CreatePolicy);
        api.MapDelete("/households/{householdId}", DeleteHouseholdAsync);
        api.MapPost("/households/{householdId}/changes", PushAsync);
        api.MapGet("/households/{householdId}/changes", PullAsync);
        api.MapPost("/households/{householdId}/invites", CreateInviteAsync);
        api.MapGet("/households/{householdId}/invites/{codeHash}", WaitForGuestAsync);
        api.MapPut("/households/{householdId}/invites/{codeHash}/answer", AnswerInviteAsync);
        api.MapPost("/invites/{codeHash}/join", JoinInviteAsync).RequireRateLimiting(JoinPolicy);
        api.MapGet("/invites/{codeHash}/answer", WaitForAnswerAsync).RequireRateLimiting(JoinPolicy);
    }

    private static async Task<IResult> CreateHouseholdAsync(
        CreateHouseholdRequest request, ServerStore store, TimeProvider time, CancellationToken cancellationToken)
    {
        if (!IsId(request.HouseholdId) || !IsHash(request.AccessHash))
        {
            return Results.BadRequest();
        }

        return await store.CreateHouseholdAsync(request.HouseholdId!, request.AccessHash!, time.GetUtcNow(), cancellationToken)
            ? Results.Created()
            : Results.Conflict();
    }

    private static async Task<IResult> DeleteHouseholdAsync(
        string householdId, HttpContext context, ServerStore store, CancellationToken cancellationToken)
    {
        if (!await IsAuthorizedAsync(context, store, householdId, cancellationToken))
        {
            return Results.Unauthorized();
        }

        await store.DeleteHouseholdAsync(householdId, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> PushAsync(
        string householdId,
        PushRequest request,
        HttpContext context,
        ServerStore store,
        ChangeSignal signal,
        IOptions<ServerOptions> options,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (!await IsAuthorizedAsync(context, store, householdId, cancellationToken))
        {
            return Results.Unauthorized();
        }

        if (!IsId(request.DeviceId) || request.Changes is null || request.Changes.Count > options.Value.MaxBatch)
        {
            return Results.BadRequest();
        }

        var payloads = new List<byte[]>(request.Changes.Count);
        foreach (var change in request.Changes)
        {
            if (!TryDecode(change, options.Value.MaxPayloadBytes, out var payload))
            {
                return Results.BadRequest();
            }

            payloads.Add(payload);
        }

        var cursor = await store.AppendChangesAsync(householdId, request.DeviceId!, payloads, time.GetUtcNow(), cancellationToken);
        signal.Notify(householdId);
        return Results.Ok(new PushResponse(cursor));
    }

    private static async Task<IResult> PullAsync(
        string householdId,
        long? after,
        string? device,
        int? wait,
        HttpContext context,
        ServerStore store,
        ChangeSignal signal,
        IOptions<ServerOptions> options,
        CancellationToken cancellationToken)
    {
        if (!await IsAuthorizedAsync(context, store, householdId, cancellationToken))
        {
            return Results.Unauthorized();
        }

        var from = Math.Max(0, after ?? 0);
        var subscription = signal.Subscribe(householdId);
        var page = await store.ReadChangesAsync(householdId, from, device, options.Value.PageSize, cancellationToken);

        if (page.Changes.Count == 0 && !page.HasMore && wait > 0)
        {
            await ChangeSignal.WaitAsync(subscription, WaitTime(wait.Value, options.Value), cancellationToken);
            page = await store.ReadChangesAsync(householdId, from, device, options.Value.PageSize, cancellationToken);
        }

        return Results.Ok(new PullResponse(
            [.. page.Changes.Select(change => new ChangeResponse(change.Seq, Convert.ToBase64String(change.Payload)))],
            page.Cursor,
            page.HasMore));
    }

    private static async Task<IResult> CreateInviteAsync(
        string householdId,
        CreateInviteRequest request,
        HttpContext context,
        ServerStore store,
        IOptions<ServerOptions> options,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (!await IsAuthorizedAsync(context, store, householdId, cancellationToken))
        {
            return Results.Unauthorized();
        }

        if (!IsHash(request.CodeHash) || !TryDecode(request.PublicKey, MaxKeyBytes, out var hostKey))
        {
            return Results.BadRequest();
        }

        var now = time.GetUtcNow();
        var expiresAt = now.AddMinutes(options.Value.InviteMinutes);

        return await store.CreateInviteAsync(request.CodeHash!, householdId, hostKey, expiresAt, now, cancellationToken)
            ? Results.Ok(new InviteResponse(options.Value.InviteMinutes * 60))
            : Results.Conflict();
    }

    private static async Task<IResult> WaitForGuestAsync(
        string householdId,
        string codeHash,
        int? wait,
        HttpContext context,
        ServerStore store,
        ChangeSignal signal,
        IOptions<ServerOptions> options,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (!await IsAuthorizedAsync(context, store, householdId, cancellationToken))
        {
            return Results.Unauthorized();
        }

        if (!IsHash(codeHash))
        {
            return Results.BadRequest();
        }

        var key = GuestKey(codeHash);
        var subscription = signal.Subscribe(key);
        var invite = await store.FindInviteAsync(codeHash, householdId, time.GetUtcNow(), cancellationToken);

        if (invite is { GuestKey: null } && wait > 0)
        {
            await ChangeSignal.WaitAsync(subscription, WaitTime(wait.Value, options.Value), cancellationToken);
            invite = await store.FindInviteAsync(codeHash, householdId, time.GetUtcNow(), cancellationToken);
        }

        signal.Forget(key);

        return invite is null
            ? Results.NotFound()
            : Results.Ok(new KeyMessage(invite.GuestKey is null ? null : Convert.ToBase64String(invite.GuestKey)));
    }

    private static async Task<IResult> AnswerInviteAsync(
        string householdId,
        string codeHash,
        PayloadMessage request,
        HttpContext context,
        ServerStore store,
        ChangeSignal signal,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (!await IsAuthorizedAsync(context, store, householdId, cancellationToken))
        {
            return Results.Unauthorized();
        }

        if (!IsHash(codeHash) || !TryDecode(request.Payload, MaxAnswerBytes, out var answer))
        {
            return Results.BadRequest();
        }

        if (!await store.AnswerInviteAsync(codeHash, householdId, answer, time.GetUtcNow(), cancellationToken))
        {
            return Results.NotFound();
        }

        signal.Notify(AnswerKey(codeHash));
        return Results.NoContent();
    }

    private static async Task<IResult> JoinInviteAsync(
        string codeHash, KeyMessage request, ServerStore store, ChangeSignal signal, TimeProvider time, CancellationToken cancellationToken)
    {
        if (!IsHash(codeHash) || !TryDecode(request.PublicKey, MaxKeyBytes, out var guestKey))
        {
            return Results.BadRequest();
        }

        var hostKey = await store.JoinInviteAsync(codeHash, guestKey, time.GetUtcNow(), cancellationToken);
        if (hostKey is null)
        {
            return Results.NotFound();
        }

        signal.Notify(GuestKey(codeHash));
        return Results.Ok(new KeyMessage(Convert.ToBase64String(hostKey)));
    }

    private static async Task<IResult> WaitForAnswerAsync(
        string codeHash,
        int? wait,
        ServerStore store,
        ChangeSignal signal,
        IOptions<ServerOptions> options,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (!IsHash(codeHash))
        {
            return Results.BadRequest();
        }

        var key = AnswerKey(codeHash);
        var subscription = signal.Subscribe(key);
        var state = await store.TakeAnswerAsync(codeHash, time.GetUtcNow(), cancellationToken);

        if (state is { Exists: true, Answer: null } && wait > 0)
        {
            await ChangeSignal.WaitAsync(subscription, WaitTime(wait.Value, options.Value), cancellationToken);
            state = await store.TakeAnswerAsync(codeHash, time.GetUtcNow(), cancellationToken);
        }

        signal.Forget(key);

        return state.Exists
            ? Results.Ok(new PayloadMessage(state.Answer is null ? null : Convert.ToBase64String(state.Answer)))
            : Results.NotFound();
    }

    private static string GuestKey(string codeHash) => $"guest:{codeHash}";

    private static string AnswerKey(string codeHash) => $"answer:{codeHash}";

    private static TimeSpan WaitTime(int seconds, ServerOptions options) =>
        TimeSpan.FromSeconds(Math.Clamp(seconds, 0, options.MaxWaitSeconds));

    private static RateLimitPartition<string> Window(HttpContext context, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ClientAddress.LimitKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window });

    private static bool IsId(string? value) =>
        value is { Length: IdLength } && value.All(character => character is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    private static bool IsHash(string? value) => value is { Length: HashLength } && Base64Url.IsValid(value);

    private static bool TryDecode(string? value, int maxBytes, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrEmpty(value) || value.Length > ((maxBytes + 2) / 3 * 4))
        {
            return false;
        }

        try
        {
            bytes = Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            return false;
        }

        return bytes.Length > 0 && bytes.Length <= maxBytes;
    }

    private static async Task<bool> IsAuthorizedAsync(HttpContext context, ServerStore store, string householdId, CancellationToken cancellationToken)
    {
        if (!IsId(householdId))
        {
            return false;
        }

        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith(BearerPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var token = header[BearerPrefix.Length..].Trim();
        if (token.Length is 0 or > MaxTokenLength)
        {
            return false;
        }

        var expected = await store.FindAccessHashAsync(householdId, cancellationToken);
        if (expected is null)
        {
            return false;
        }

        var actual = Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(actual), Encoding.UTF8.GetBytes(expected));
    }
}
