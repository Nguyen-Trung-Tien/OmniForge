using System.Diagnostics.CodeAnalysis;

namespace OmniForge.Core.Common;

/// <summary>
/// Standardized typed error payload carrying canonical code, localization resource key,
/// correlation identifier, structured metadata, and transience indicator.
/// </summary>
public sealed record AppError(
    string Code,
    string ResourceKey,
    string CorrelationId,
    IReadOnlyDictionary<string, string>? Details = null,
    bool IsTransient = false)
{
    public static AppError FromCode(
        string code,
        IReadOnlyDictionary<string, string>? details = null,
        string? correlationId = null,
        bool? isTransient = null) =>
        new(
            code,
            ErrorCodes.GetResourceKey(code),
            string.IsNullOrWhiteSpace(correlationId) ? CorrelationContext.CurrentId : correlationId,
            details,
            isTransient ?? ErrorCodes.IsTransient(code));

    public Error ToError() => new(Code, ResourceKey, CorrelationId, Details, IsTransient);
}

/// <summary>
/// Encapsulates a typed error code, localization key, correlation ID, and optional structured details.
/// </summary>
public readonly record struct Error
{
    public string Code { get; }
    public string ResourceKey { get; }
    public string CorrelationId { get; }
    public IReadOnlyDictionary<string, string>? Details { get; }
    public bool IsTransient { get; }
    public string Message { get; }

    public Error(string code, string message)
        : this(
            code,
            ErrorCodes.GetResourceKey(code),
            CorrelationContext.CurrentId,
            null,
            ErrorCodes.IsTransient(code),
            message)
    {
    }

    public Error(
        string code,
        string resourceKey,
        string correlationId,
        IReadOnlyDictionary<string, string>? details = null,
        bool isTransient = false,
        string? diagnosticFallback = null)
    {
        Code = code ?? string.Empty;
        ResourceKey = string.IsNullOrWhiteSpace(resourceKey) ? ErrorCodes.GetResourceKey(Code) : resourceKey;
        CorrelationId = string.IsNullOrWhiteSpace(correlationId)
            ? (string.IsNullOrEmpty(Code) ? string.Empty : CorrelationContext.CurrentId)
            : correlationId;
        Details = details;
        IsTransient = isTransient;
        Message = !string.IsNullOrEmpty(diagnosticFallback)
            ? diagnosticFallback
            : (!string.IsNullOrEmpty(ResourceKey) ? ResourceKey : Code);
    }

    public static readonly Error None = new(string.Empty, string.Empty, string.Empty, null, false, string.Empty);
    public static readonly Error NullValue = FromCode(ErrorCodes.VALIDATION_EMPTY_INPUT);
    public static readonly Error Cancelled = FromCode(ErrorCodes.INTERNAL_CANCELLED);

    public static Error FromCode(
        string code,
        IReadOnlyDictionary<string, string>? details = null,
        string? correlationId = null,
        bool? isTransient = null) =>
        new(
            code,
            ErrorCodes.GetResourceKey(code),
            string.IsNullOrWhiteSpace(correlationId) ? CorrelationContext.CurrentId : correlationId,
            details,
            isTransient ?? ErrorCodes.IsTransient(code));

    public AppError ToAppError() => new(Code, ResourceKey, CorrelationId, Details, IsTransient);

    public bool HasError => !string.IsNullOrEmpty(Code);

    public override string ToString() => string.IsNullOrEmpty(Code) ? "None" : $"[{Code}] ({CorrelationId}) {ResourceKey}";

    public static implicit operator Error(AppError appError)
    {
        ArgumentNullException.ThrowIfNull(appError);
        return appError.ToError();
    }
}

/// <summary>
/// Represents the outcome of an operation without a return value.
/// </summary>
public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    protected Result(bool isSuccess, Error error)
    {
        if (isSuccess && error.HasError)
        {
            throw new InvalidOperationException("A successful result cannot contain an error.");
        }

        if (!isSuccess && !error.HasError)
        {
            throw new InvalidOperationException("A failure result must contain an error.");
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, Error.None);

    public static Result Failure(Error error) => new(false, error);

    public static Result Failure(AppError error) => new(false, error.ToError());

    public static Result Failure(string code, IReadOnlyDictionary<string, string>? details = null, string? correlationId = null) =>
        new(false, Error.FromCode(code, details, correlationId));

    public static Result Failure(string code, string message) => new(false, new Error(code, message));

    public static Result Failure(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception is OperationCanceledException
            ? Failure(ErrorCodes.INTERNAL_CANCELLED)
            : Failure(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["exceptionType"] = exception.GetType().Name });
    }

    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static Result<T> SuccessNullable<T>(T value) => Result<T>.SuccessNullable(value);

    public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);

    public static Result<T> Failure<T>(AppError error) => Result<T>.Failure(error);

    public static Result<T> Failure<T>(string code, IReadOnlyDictionary<string, string>? details = null, string? correlationId = null) =>
        Result<T>.Failure(Error.FromCode(code, details, correlationId));

    public static Result<T> Failure<T>(string code, string message) => Result<T>.Failure(new Error(code, message));

    public static Result<T> Failure<T>(Exception exception) => Result<T>.Failure(exception);
}

/// <summary>
/// Represents the outcome of an operation producing a typed value of <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The type of the returned value.</typeparam>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(bool isSuccess, T? value, Error error) : base(isSuccess, error)
    {
        _value = value;
    }

    /// <summary>
    /// Gets the payload value when the operation succeeded.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when attempting to access value on a failed result.</exception>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"Cannot access {nameof(Value)} on a failed result: {Error}");

    /// <summary>
    /// Attempts to extract the value safely.
    /// </summary>
    public bool TryGetValue([NotNullWhen(true)] out T? value)
    {
        if (IsSuccess && _value is not null)
        {
            value = _value;
            return true;
        }

        value = default;
        return false;
    }

    public static Result<T> Success(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Result<T>(true, value, Error.None);
    }

    public static Result<T> SuccessNullable(T value) => new(true, value, Error.None);

    public new static Result<T> Failure(Error error) => new(false, default, error);

    public new static Result<T> Failure(AppError error) => new(false, default, error.ToError());

    public new static Result<T> Failure(string code, IReadOnlyDictionary<string, string>? details = null, string? correlationId = null) =>
        new(false, default, Error.FromCode(code, details, correlationId));

    public new static Result<T> Failure(string code, string message) => new(false, default, new Error(code, message));

    public new static Result<T> Failure(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception is OperationCanceledException
            ? Failure(ErrorCodes.INTERNAL_CANCELLED)
            : Failure(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["exceptionType"] = exception.GetType().Name });
    }

    /// <summary>
    /// Maps the result payload to another type via <paramref name="selector"/> if successful.
    /// </summary>
    public Result<TResult> Map<TResult>(Func<T, TResult> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return IsSuccess ? Result<TResult>.Success(selector(Value)) : Result<TResult>.Failure(Error);
    }

    /// <summary>
    /// Chains another operation returning a <see cref="Result{TResult}"/> if this result is successful.
    /// </summary>
    public Result<TResult> Bind<TResult>(Func<T, Result<TResult>> binder)
    {
        ArgumentNullException.ThrowIfNull(binder);
        return IsSuccess ? binder(Value) : Result<TResult>.Failure(Error);
    }

    /// <summary>
    /// Matches on the success or failure states.
    /// </summary>
    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<Error, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        return IsSuccess ? onSuccess(Value) : onFailure(Error);
    }

    public static implicit operator Result<T>(T value) => Success(value);
}
