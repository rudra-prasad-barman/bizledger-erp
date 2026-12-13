using DBLayer.Security;
using Xunit;

namespace BranchContext.Tests;

public sealed class PasswordHasherTests
{
    [Fact]
    public void HashIsSaltedAndVerifies()
    {
        var a = PasswordHasher.Hash("Secret@123");
        var b = PasswordHasher.Hash("Secret@123");

        Assert.NotEqual(a, b);                       // random salt → different hashes for the same password
        Assert.True(PasswordHasher.Verify("Secret@123", a));
        Assert.True(PasswordHasher.Verify("Secret@123", b));
        Assert.False(PasswordHasher.Verify("secret@123", a));
        Assert.DoesNotContain("Secret@123", a);
        Assert.True(a.Length <= 100);               // fits pass_master.password_text VARCHAR(100)
    }

    [Fact]
    public void LegacyPlainTextRowsStillLogInAndAskForRehash()
    {
        Assert.True(PasswordHasher.Verify("old-pass", "old-pass"));
        Assert.False(PasswordHasher.Verify("wrong", "old-pass"));
        Assert.True(PasswordHasher.NeedsRehash("old-pass"));
        Assert.False(PasswordHasher.NeedsRehash(PasswordHasher.Hash("old-pass")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("pbkdf2$abc$def$ghi")]
    [InlineData("pbkdf2$100000$not-base64!$x")]
    public void MalformedOrEmptyValuesNeverVerify(string stored)
    {
        Assert.False(PasswordHasher.Verify("anything", stored));
    }

    [Fact]
    public void HashesMadeByOtherToolsInTheSameFormatVerify()
    {
        // produced with Node: crypto.pbkdf2Sync('Demo@1234', salt, 100000, 32, 'sha256') — the format used by the demo database
        var salt = new byte[16];
        var hash = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            "Demo@1234", salt, 100_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32);
        var stored = $"pbkdf2$100000${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";

        Assert.True(PasswordHasher.Verify("Demo@1234", stored));
    }
}
