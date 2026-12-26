namespace WorkOrderHub.Api.Errors;

// Services throw these. They know nothing about HTTP; ApiExceptionHandler picks the status code.

// The thing in the URL does not exist: 404.
public class NotFoundException(string message) : Exception(message);

// The request is fine, but the current state does not allow it: 409.
public class ConflictException(string message) : Exception(message);

// One field in the body has a wrong value that only the service can check: 400.
public class InvalidFieldException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
