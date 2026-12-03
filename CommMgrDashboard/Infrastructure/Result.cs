namespace CommMgrDashboard.Infrastructure;

/// <summary>
/// The JSON shape dashboard.js expects back from the action buttons:
/// Type is "Ok" or "Error". Same shape as the original app's Result&lt;T&gt;.
/// </summary>
public class Result<T>
{
    public string Type { get; private set; }
    public T Data { get; set; }
    public string SuccessMessage { get; set; }
    public string ErrorMessage { get; set; }

    public static Result<T> Ok(T data = default) => new() { Type = "Ok", Data = data };

    public static Result<T> Fail(string errorMessage) => new() { Type = "Error", ErrorMessage = errorMessage };
}
