using System.Buffers.Text;
using Microsoft.Extensions.DependencyInjection;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Infrastructure;

namespace ReminderService.UnitTests.InfrastructureTests.Security;

public class SecretTokenServiceTests
{
    [Test]
    public void GenerateToken_ReturnsIndependentUnpaddedBase64UrlTokens()
    {
        using var provider = new ServiceCollection().AddInfrastructure("Host=localhost").BuildServiceProvider();
        var service = provider.GetRequiredService<ISecretTokenService>();
        var token = service.GenerateToken();

        Assert.That(token, Is.Not.EqualTo(service.GenerateToken()));
        Assert.That(token, Does.Match("^[A-Za-z0-9_-]{43}$"));
        Assert.That(Base64Url.DecodeFromChars(token), Has.Length.EqualTo(32));
        Assert.That(SecretTokenFormat.IsValid(token), Is.True);
    }

    [Test]
    public void HashToken_PreservesUppercaseSha256AndCaseSensitivity()
    {
        using var provider = new ServiceCollection().AddInfrastructure("Host=localhost").BuildServiceProvider();
        var service = provider.GetRequiredService<ISecretTokenService>();

        Assert.That(service.HashToken("abc"),
            Is.EqualTo("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD"));
        Assert.That(service.HashToken("ABC"), Is.Not.EqualTo(service.HashToken("abc")));
    }

    [Test]
    public void IsValid_AcceptsUrlSafeAlphabetOnlyAtExpectedLength()
    {
        var prefix = new string('A', 40);
        Assert.That(SecretTokenFormat.IsValid(prefix + "-_A"), Is.True);
        Assert.That(SecretTokenFormat.IsValid(prefix + "+/A"), Is.False);
        Assert.That(SecretTokenFormat.IsValid(prefix + "AA="), Is.False);
        Assert.That(SecretTokenFormat.IsValid(prefix + "A A"), Is.False);
        Assert.That(SecretTokenFormat.IsValid(prefix + "AA"), Is.False);
        Assert.That(SecretTokenFormat.IsValid(prefix + "AAAA"), Is.False);
        Assert.That(SecretTokenFormat.IsValid(null), Is.False);
    }
}
