using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public sealed record DeliveryForClaim(Delivery Delivery, ReminderOccurrence Occurrence);
