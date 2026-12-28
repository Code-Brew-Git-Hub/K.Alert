using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ReminderService.Contracts;

namespace ReminderService.DeliveryWorker;

internal sealed record DeliveryClaim(ClaimedDeliveryItem Item, DateTimeOffset ApiDate, long RequestStarted);

internal sealed class DeliveryApiClient(
    IHttpClientFactory clients,
    IOptions<DeliveryWorkerOptions> options,
    TimeProvider clock)
{
    private const string Deliveries = "api/internal/v1/deliveries";

    public async Task<IReadOnlyList<DeliveryClaim>> ClaimAsync(int maxCount, CancellationToken cancellationToken)
    {
        if (maxCount is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(maxCount));

        using var client = clients.CreateClient(DependencyInjection.DeliveryApiClientName);
        using var timeout = new CancellationTokenSource(options.Value.ClaimRequestTimeout, clock);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        var request = new ClaimDeliveriesRequest { MaxCount = maxCount };
        var started = clock.GetTimestamp();
        using var response = await client.PostAsJsonAsync($"{Deliveries}/claim", request, deadline.Token);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.OK)
            throw new HttpRequestException("Unexpected claim response.", null, response.StatusCode);

        var envelope = await response.Content.ReadFromJsonAsync<ApiEnvelope<ClaimedDeliveryBatch>>(deadline.Token);
        if (envelope?.Data?.Items is not { } items || items.Count > maxCount
                                                   || items.Any(item =>
                                                       item is null || item.DeliveryId == Guid.Empty ||
                                                       item.ClaimToken == Guid.Empty)
                                                   || items.DistinctBy(item => item.DeliveryId).Count() != items.Count)
            throw new JsonException("Invalid delivery batch.");

        if (items.Count == 0)
            return [];

        var apiDate = response.Headers.Date ?? throw new HttpRequestException("Missing API response date.");
        return items.Select(item => new DeliveryClaim(item, apiDate, started)).ToArray();
    }

    public async Task<HttpStatusCode> ReportResultAsync(Guid deliveryId, DeliveryResultRequest result,
        TimeSpan remainingBudget, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(remainingBudget, TimeSpan.Zero);
        var duration = remainingBudget < options.Value.ResultRequestTimeout
            ? remainingBudget
            : options.Value.ResultRequestTimeout;

        using var client = clients.CreateClient(DependencyInjection.DeliveryApiClientName);
        using var timeout = new CancellationTokenSource(duration, clock);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        using var response = await client.PostAsJsonAsync($"{Deliveries}/{deliveryId}/result", result, deadline.Token);
        return response.StatusCode;
    }
}
