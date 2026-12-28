using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReminderService.Contracts;
using ReminderService.DeliveryWorker;

namespace ReminderService.UnitTests.DeliveryWorkerTests;

public class DeliveryProcessorTests
{
    private static readonly DateTimeOffset ApiDate = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly ClaimedDeliveryItem item = new(Guid.NewGuid(), Guid.NewGuid(), ApiDate.UtcDateTime,
        "Telegram", new DeliveryDestination("-1001234567890"), "<title>", "*text*", 1, Guid.NewGuid(),
        ApiDate.AddMinutes(5).UtcDateTime);

    private Clock clock = null!;
    private DeliveryProcessor processor = null!;
    private Transport transport = null!;

    [SetUp]
    public void SetUp()
    {
        clock = new Clock();
        transport = new Transport();
        var options = Options.Create(new DeliveryWorkerOptions());
        var telegram = new TelegramSender(transport, Options.Create(new TelegramOptions { BotToken = "123:test" }),
            clock, NullLogger<TelegramSender>.Instance);
        var api = new DeliveryApiClient(transport, options, clock);
        processor = new DeliveryProcessor(telegram, api, options, clock, NullLogger<DeliveryProcessor>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        transport.Dispose();
    }

    [Test]
    public async Task Process_LostResultResponse_ResendsIdenticalResultWithoutSendingTelegramAgain()
    {
        transport.Report = () => transport.Results.Count == 1
            ? throw new HttpRequestException()
            : HttpStatusCode.NoContent;

        await ProcessAsync();

        Assert.That(transport.Sends, Is.EqualTo(1));
        Assert.That(transport.Results, Has.Count.EqualTo(2));
        Assert.That(transport.Results[1], Is.EqualTo(transport.Results[0]));
        Assert.That(transport.Result.ClaimToken, Is.EqualTo(item.ClaimToken));
        Assert.That(transport.Result.Outcome, Is.EqualTo("Sent"));
        Assert.That(transport.Result.SentAt, Is.EqualTo("2026-12-01T04:00:00.0000000Z"));
        Assert.That(transport.Result.ExternalMessageId, Is.EqualTo("321"));
        Assert.That(transport.ResultUrl, Is.EqualTo($"/api/internal/v1/deliveries/{item.DeliveryId}/result"));
        Assert.That(transport.TelegramUrl, Is.EqualTo("https://api.telegram.org/bot123:test/sendMessage"));
        using var payload = JsonDocument.Parse(transport.Payload);
        Assert.That(payload.RootElement.GetProperty("text").GetString(), Is.EqualTo("<title>\n\n*text*"));
        Assert.That(payload.RootElement.GetProperty("chat_id").GetInt64(), Is.EqualTo(-1001234567890));
        Assert.That(payload.RootElement.TryGetProperty("parse_mode", out _), Is.False);
    }

    [TestCase(429, "RetryableFailure", 75)]
    [TestCase(403, "Blocked", null)]
    [TestCase(503, "RetryableFailure", null)]
    [TestCase(401, "RetryableFailure", null)]
    public async Task Process_TelegramError_ReportsSafeFailureOnce(int status, string outcome, int? retryAfter)
    {
        transport.TelegramStatus = (HttpStatusCode)status;

        await ProcessAsync();

        Assert.That(transport.Sends, Is.EqualTo(1));
        Assert.That(transport.Results, Has.Count.EqualTo(1));
        Assert.That(transport.Result.Outcome, Is.EqualTo(outcome));
        Assert.That(transport.Result.RetryAfterSeconds, Is.EqualTo(retryAfter));
        Assert.That(transport.Result.SentAt, Is.Null);
        Assert.That(transport.Result.Error!.Message, Does.Not.Contain("sensitive"));
    }

    [TestCase(209, 1)]
    [TestCase(210, 0)]
    public async Task Process_UsesServerClockAndElapsedTime_RequiresNinetySeconds(int elapsed, int sends)
    {
        clock.Elapsed = TimeSpan.FromSeconds(elapsed);

        await ProcessAsync();

        Assert.That(transport.Sends, Is.EqualTo(sends));
        Assert.That(transport.Results, Has.Count.EqualTo(sends));
    }

    [Test]
    public void Process_CancelledBeforeSend_DoesNotContactTelegramOrReportFailure()
    {
        Assert.CatchAsync<OperationCanceledException>(() =>
            processor.ProcessAsync(new DeliveryClaim(item, ApiDate, 0), new CancellationToken(true)));

        Assert.That(transport.Sends, Is.Zero);
        Assert.That(transport.Results, Is.Empty);
    }

    [TestCase(400)]
    [TestCase(404)]
    [TestCase(409)]
    public async Task Process_RejectedResult_StopsReporting(int status)
    {
        transport.Report = () => (HttpStatusCode)status;

        await ProcessAsync();

        Assert.That(transport.Results, Has.Count.EqualTo(1));
        Assert.That(transport.Sends, Is.EqualTo(1));
    }

    [TestCase(500, 5)]
    [TestCase(401, 30)]
    public async Task Process_TransientResultFailure_StopsBeforeSafetyMargin(int status, int delay)
    {
        transport.Report = () => (HttpStatusCode)status;

        await ProcessAsync();

        // 300 seconds minus one second for Date precision and 15 seconds of safety margin.
        Assert.That(transport.Results, Has.Count.EqualTo(1 + 283 / delay));
        Assert.That(transport.Sends, Is.EqualTo(1));
        Assert.That(clock.Elapsed, Is.LessThan(TimeSpan.FromSeconds(284)));
    }

    private Task ProcessAsync()
    {
        return processor.ProcessAsync(new DeliveryClaim(item, ApiDate, 0), CancellationToken.None);
    }

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Elapsed { get; set; }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            return Elapsed.Ticks;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return ApiDate.AddHours(4) + Elapsed;
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            // Complete retry waits immediately. HTTP requests complete synchronously in Transport.
            if (dueTime == TimeSpan.FromSeconds(5) || dueTime == TimeSpan.FromSeconds(30))
            {
                Elapsed += dueTime;
                dueTime = TimeSpan.Zero;
            }

            return base.CreateTimer(callback, state, dueTime, period);
        }
    }

    private sealed class Transport : HttpMessageHandler, IHttpClientFactory
    {
        public int Sends { get; private set; }
        public string Payload { get; private set; } = "";
        public string? TelegramUrl { get; private set; }
        public string? ResultUrl { get; private set; }
        public List<string> Results { get; } = [];

        public DeliveryResultRequest Result =>
            JsonSerializer.Deserialize<DeliveryResultRequest>(Results[0], JsonSerializerOptions.Web)!;

        public HttpStatusCode TelegramStatus { get; set; } = HttpStatusCode.OK;
        public Func<HttpStatusCode> Report { get; set; } = () => HttpStatusCode.NoContent;

        public HttpClient CreateClient(string name)
        {
            return new HttpClient(this, false)
            {
                BaseAddress = new Uri(name == DependencyInjection.TelegramClientName
                    ? "https://api.telegram.org/"
                    : "https://api.example.test/")
            };
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (request.RequestUri!.Host == "api.telegram.org")
            {
                Sends++;
                TelegramUrl = request.RequestUri.AbsoluteUri;
                Payload = body;
                return new HttpResponseMessage(TelegramStatus)
                {
                    Content = TelegramStatus == HttpStatusCode.OK
                        ? JsonContent.Create(new { ok = true, result = new { message_id = 321 } })
                        : JsonContent.Create(new
                        {
                            ok = false,
                            error_code = (int)TelegramStatus,
                            description = "sensitive",
                            parameters = new { retry_after = 75 }
                        })
                };
            }

            ResultUrl = request.RequestUri.AbsolutePath;
            Assert.That(Results.Count, Is.LessThan(60), "Result reporting exceeded the lease.");
            Results.Add(body);
            return new HttpResponseMessage(Report());
        }
    }
}
