using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ReminderService.Application.Abstractions.Security;
using ReminderService.Infrastructure;

namespace ReminderService.UnitTests.InfrastructureTests.Security;

public class PasswordHasherTests
{
    private const string Password = "Проверка-123!";

    [Test]
    public void Hash_UsesIndividualSaltsAndConfiguredIdentityFormat()
    {
        using var provider = CreateProvider(230_000);
        var hasher = provider.GetRequiredService<IPasswordHasher>();
        var hash = hasher.Hash(Password);

        Assert.That(hasher.Hash(Password), Is.Not.EqualTo(hash));
        var identity =
            new PasswordHasher<object>(Options.Create(new PasswordHasherOptions { IterationCount = 230_000 }));
        Assert.That(identity.VerifyHashedPassword(new object(), hash, Password),
            Is.EqualTo(PasswordVerificationResult.Success));
        Assert.That(hasher.Verify(Password, hash), Is.True);
        Assert.That(hasher.Verify("wrong", hash), Is.False);
    }

    [Test]
    public void Verify_RecognizesValidPasswordWhenIterationCountIncreases()
    {
        using var provider = CreateProvider();
        var hasher = provider.GetRequiredService<IPasswordHasher>();
        var identity =
            new PasswordHasher<object>(Options.Create(new PasswordHasherOptions { IterationCount = 100_000 }));
        Assert.That(hasher.Verify(Password, identity.HashPassword(new object(), Password)), Is.True);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("invalid!")]
    [TestCase("AQ==")]
    public void Verify_MissingOrMalformedHash_ReturnsFalse(string? hash)
    {
        using var provider = CreateProvider();
        Assert.That(provider.GetRequiredService<IPasswordHasher>().Verify(Password, hash), Is.False);
    }

    [Test]
    public void Configuration_RejectsIterationCountBelowMinimum()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateProvider(219_999));
    }

    private static ServiceProvider CreateProvider(int? iterations = null)
    {
        return new ServiceCollection()
            .AddInfrastructure("Host=localhost", iterations)
            .BuildServiceProvider();
    }
}
