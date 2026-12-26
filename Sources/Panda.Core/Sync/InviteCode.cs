using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Panda.Core.Sync;

public static class InviteCode
{
    public const int Length = 8;

    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private const int GroupSize = 4;
    private const int HashIterations = 200_000;
    private const int HashSize = 32;

    private static readonly byte[] HashSalt = Encoding.UTF8.GetBytes("panda/invite/v1");

    public static string Generate() => RandomNumberGenerator.GetString(Alphabet, Length);

    public static string Format(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return code.Length == Length ? $"{code[..GroupSize]}-{code[GroupSize..]}" : code;
    }

    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var builder = new StringBuilder(Length);
        foreach (var character in input)
        {
            if (char.IsWhiteSpace(character) || character is '-' or '_' or '.')
            {
                continue;
            }

            var upper = char.ToUpperInvariant(character);
            if (!Alphabet.Contains(upper, StringComparison.Ordinal) || builder.Length == Length)
            {
                return null;
            }

            builder.Append(upper);
        }

        return builder.Length == Length ? builder.ToString() : null;
    }

    public static string Hash(string code)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);

        return Base64Url.EncodeToString(
            Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(code), HashSalt, HashIterations, HashAlgorithmName.SHA256, HashSize));
    }
}