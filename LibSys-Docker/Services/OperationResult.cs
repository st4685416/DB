namespace LibSysWeb.Services;

/// <summary>
/// Результат виконання бізнес-операції із статусом та локалізованим повідомленням.
/// </summary>
public class OperationResult
{
    public bool IsSuccess { get; }
    public string Message { get; }
    public int? EntityId { get; }

    private OperationResult(bool isSuccess, string message, int? entityId = null)
    {
        IsSuccess = isSuccess;
        Message = message;
        EntityId = entityId;
    }

    public static OperationResult Success(string message = "", int? entityId = null) =>
        new(true, message, entityId);

    public static OperationResult Failure(string message) =>
        new(false, message);
}
