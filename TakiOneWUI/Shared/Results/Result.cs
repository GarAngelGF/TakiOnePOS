namespace TakiOneWUI.Shared.Results;

public class Result
{
    protected Result(bool isSuccess, string? errorCode, string? errorMessage)
    {
        IsSuccess = isSuccess;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public string? ErrorCode { get; }
    public string? ErrorMessage { get; }

    public static Result Ok() => new(true, null, null);

    public static Result Fail(string errorCode, string errorMessage) =>
        new(false, errorCode, errorMessage);

    public static Result<T> Ok<T>(T value) => Result<T>.Success(value);

    public static Result<T> Fail<T>(string errorCode, string errorMessage) =>
        Result<T>.Failure(errorCode, errorMessage);
}

public class Result<T> : Result
{
    private Result(bool isSuccess, T? value, string? errorCode, string? errorMessage)
        : base(isSuccess, errorCode, errorMessage)
    {
        Value = value;
    }

    public T? Value { get; }

    public static Result<T> Success(T value) => new(true, value, null, null);

    public static Result<T> Failure(string errorCode, string errorMessage) =>
        new(false, default, errorCode, errorMessage);

    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<string, string, TResult> onFailure) =>
        IsSuccess
            ? onSuccess(Value!)
            : onFailure(ErrorCode ?? ErrorCodes.UnexpectedError, ErrorMessage ?? "Error inesperado.");

    public static implicit operator Result<T>(T value) => Success(value);
}
