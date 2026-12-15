using ReminderService.DeliveryWorker;

namespace ReminderService.UnitTests.DeliveryWorkerTests;

public class LeaseConfigurationTests
{
    [TestCase(104, false)]
    [TestCase(105, true)]
    [TestCase(300, true)]
    public void LeaseMustCoverClaimTimeoutAndRemainingBudget(int seconds, bool valid)
    {
        var settings = new DeliveryWorkerOptions { LeaseDuration = TimeSpan.FromSeconds(seconds) };
        Assert.That(settings.HasValidTiming(), Is.EqualTo(valid));
    }
}
