using Panda.Core.Sync;

namespace Panda.Tests.Sync;

public sealed class InviteQrTests
{
    [Fact]
    public void ToQrText_PutsTheCodeBehindThePandaPrefix()
    {
        Assert.Equal("PANDA:ABCD-EFGH", InviteCode.ToQrText("abcd efgh"));
        Assert.Throws<ArgumentException>(() => InviteCode.ToQrText("ABC"));
    }

    [Theory]
    [InlineData("PANDA:ABCD-EFGH", "ABCDEFGH")]
    [InlineData("  panda:abcd efgh\n", "ABCDEFGH")]
    [InlineData("ABCD-EFGH", "ABCDEFGH")]
    [InlineData("PANDA:ABC", null)]
    [InlineData("PANDA:ABCD-EFG1", null)]
    [InlineData("https://example.com/ABCDEFGH", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void FromQrText_KeepsOnlyPandaInvitations(string? scanned, string? expected)
    {
        Assert.Equal(expected, InviteCode.FromQrText(scanned));
    }

    [Fact]
    public void Create_ForAnInvitation_GivesTheSmallestQrCode()
    {
        var matrix = QrMatrix.Create(InviteCode.ToQrText("ABCDEFGH"));

        Assert.Equal(21, matrix.Size);
        Assert.True(matrix.IsDark(0, 0));
        Assert.True(matrix.IsDark(0, 20));
        Assert.True(matrix.IsDark(20, 0));
        Assert.False(matrix.IsDark(1, 1));
        Assert.False(matrix.IsDark(-1, 0));
        Assert.False(matrix.IsDark(0, 21));
    }

    [Fact]
    public void Create_CanBeReadBack()
    {
        for (var attempt = 0; attempt < 25; attempt++)
        {
            var code = InviteCode.Generate();

            var read = QrReader.Read(QrMatrix.Create(InviteCode.ToQrText(code)));

            Assert.Equal(InviteCode.ToQrText(code), read);
            Assert.Equal(code, InviteCode.FromQrText(read));
        }
    }
}
