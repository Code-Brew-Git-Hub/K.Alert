using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public sealed record DeliveryForManagement(Delivery Delivery, string ChannelName);
