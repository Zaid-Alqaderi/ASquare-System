namespace A.Square.InternalSystem.Modules.Files.Application;

public sealed class FileValidationException(string message) : Exception(message);

public sealed class FileTooLargeException : Exception;

public sealed class FileAccessDeniedException : Exception;

public sealed class RepositoryFileNotFoundException : Exception;

public sealed class FileNotCleanException : Exception;

public sealed class FileDependencyUnavailableException(string message) : Exception(message);

public sealed class FileConcurrencyException : Exception;

public sealed class FileStorageConsistencyException(Exception operationFailure, Exception compensationFailure)
    : Exception("File storage and metadata persistence could not be kept consistent.", operationFailure)
{
    public Exception CompensationFailure { get; } = compensationFailure;
}
