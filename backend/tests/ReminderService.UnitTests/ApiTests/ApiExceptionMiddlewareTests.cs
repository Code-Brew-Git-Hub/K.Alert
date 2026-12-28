using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using ReminderService.Api.Http;
using ReminderService.Application.Errors;
using ReminderService.Domain.Enums;
using ReminderService.Domain.Exceptions;

namespace ReminderService.UnitTests.ApiTests;

public class ApiExceptionMiddlewareTests
{
    [TestCase(DomainValidationError.InvalidDisplayName, "displayName")]
    [TestCase(DomainValidationError.InvalidEmail, "email")]
    [TestCase(DomainValidationError.InvalidName, "name")]
    [TestCase(DomainValidationError.InvalidRole, "role")]
    [TestCase(DomainValidationError.InvalidTitle, "title")]
    [TestCase(DomainValidationError.InvalidText, "text")]
    [TestCase(DomainValidationError.InvalidStartLocalDate, "startLocalDate")]
    [TestCase(DomainValidationError.InvalidEndLocalDate, "endLocalDate")]
    [TestCase(DomainValidationError.InvalidTimeZoneId, "timeZoneId")]
    [TestCase(DomainValidationError.InvalidRepeatUnit, "repeatUnit")]
    [TestCase(DomainValidationError.InvalidRepeatInterval, "repeatInterval")]
    public async Task Validation_UsesSameFieldAcrossLayers(DomainValidationError error, string field)
    {
        var exception = new DomainValidationException(error, "Проверьте значение.");
        var direct = await Invoke(exception, 400, "validation_error");
        var translated = await Invoke(ApplicationValidationException.FromDomain(exception), 400, "validation_error");
        var errors = direct.GetProperty("errors");
        Assert.That(errors.GetProperty(field)[0].GetString(), Is.EqualTo(exception.Message));
        Assert.That(JsonElement.DeepEquals(errors, translated.GetProperty("errors")), Is.True);
    }

    [TestCase(DomainError.DeliveryChannelDeleted, 409, "delivery_channel_deleted")]
    [TestCase(DomainError.ReminderDeleted, 409, "reminder_deleted")]
    [TestCase(DomainError.ConnectionRequestExpired, 410, "connection_request_expired")]
    [TestCase(DomainError.ChatNotSelected, 409, "chat_not_selected")]
    [TestCase(DomainError.ConnectionRequestAlreadyCompleted, 409, "connection_request_already_completed")]
    [TestCase(DomainError.InvitationAlreadyAccepted, 409, "invitation_already_accepted")]
    [TestCase(DomainError.InvitationExpired, 410, "invitation_expired")]
    [TestCase(DomainError.InvitationRevoked, 410, "invitation_revoked")]
    [TestCase(DomainError.InvalidReminderState, 409, "invalid_reminder_state")]
    [TestCase(DomainError.NoFutureOccurrences, 409, "no_future_occurrences")]
    [TestCase(DomainError.InvalidDeliveryState, 409, "invalid_delivery_state")]
    [TestCase(DomainError.DeliveryClaimMismatch, 409, "claim_mismatch")]
    [TestCase(DomainError.DeliveryClaimExpired, 409, "claim_expired")]
    [TestCase(DomainError.DeliveryResultConflict, 409, "result_conflict")]
    public async Task Rule_ReturnsExpectedStatusAndCode(DomainError error, int status, string code)
    {
        await Invoke(new DomainRuleException(error, "Операция недоступна."), status, code);
    }

    [Test]
    public async Task UnknownValidationCode_ReturnsInternalError()
    {
        await Invoke(new DomainValidationException((DomainValidationError)999, "unknown"), 500, "internal_error");
    }

    [Test]
    public async Task InternalArgumentError_DoesNotExposeDetails()
    {
        var body = await Invoke(new ArgumentException("internal detail", "title"), 500, "internal_error");
        Assert.That(body.GetRawText(), Does.Not.Contain("internal detail"));
    }

    private static async Task<JsonElement> Invoke(Exception exception, int status, string code)
    {
        var middleware = new ApiExceptionMiddleware(_ => throw exception, NullLogger<ApiExceptionMiddleware>.Instance);
        var context = new DefaultHttpContext();
        using var stream = new MemoryStream();
        context.Response.Body = stream;
        await middleware.InvokeAsync(context);

        Assert.That(context.Response.StatusCode, Is.EqualTo(status));
        stream.Position = 0;
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(stream);
        Assert.That(body.GetProperty("code").GetString(), Is.EqualTo(code));
        return body;
    }
}
