using ReminderService.Application.Deliveries;

namespace ReminderService.UnitTests.ApplicationTests.DeliveriesTests;

public class RetryPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    [TestCase(1, 1)]
    [TestCase(2, 5)]
    [TestCase(3, 15)]
    [TestCase(4, 30)]
    [TestCase(5, 60)]
    [TestCase(6, 60)]
    [TestCase(int.MaxValue, 60)]
    public void NextAttempt_UsesAttemptCount(int attempts, int minutes)
    {
        Assert.That(new RetryPolicy().GetNextAttemptAt(attempts, Now), Is.EqualTo(Now.AddMinutes(minutes)));
    }

    [TestCase(30, 60)]
    [TestCase(60, 60)]
    [TestCase(300, 300)]
    [TestCase(int.MaxValue, int.MaxValue)]
    public void NextAttempt_UsesLargerDelay(int requested, int expected)
    {
        Assert.That(new RetryPolicy().GetNextAttemptAt(1, Now, requested), Is.EqualTo(Now.AddSeconds(expected)));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void NextAttempt_InvalidCount_Throws(int attempts)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetryPolicy().GetNextAttemptAt(attempts, Now));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void NextAttempt_InvalidRequestedDelay_Throws(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetryPolicy().GetNextAttemptAt(1, Now, seconds));
    }

    [Test]
    public void CustomIntervals_AreCopiedAndLastIntervalRepeats()
    {
        var intervals = new[] { TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20) };
        var policy = new RetryPolicy(intervals);
        intervals[0] = TimeSpan.Zero;
        Assert.That(policy.GetNextAttemptAt(1, Now), Is.EqualTo(Now.AddSeconds(10)));
        Assert.That(policy.GetNextAttemptAt(10, Now), Is.EqualTo(Now.AddSeconds(20)));
    }

    [Test]
    public void InvalidConfiguration_Throws()
    {
        Assert.Throws<ArgumentException>(() => new RetryPolicy([]));
        Assert.Throws<ArgumentException>(() => new RetryPolicy([TimeSpan.Zero]));
    }
}
