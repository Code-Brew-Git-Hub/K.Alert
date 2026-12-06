namespace ReminderService.Application.Common;

// default означает отсутствующее поле. Конструктор отмечает поле переданным,
// в том числе при явном null, который сценарий может отклонить.
public readonly record struct OptionalField<T>
{
    public OptionalField(T? value)
    {
        Value = value;
        IsSpecified = true;
    }

    public bool IsSpecified { get; }
    public T? Value { get; }
}
