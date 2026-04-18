using Serilog;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace store_app_apis.Helper
{
    /// <summary>
    /// Centralized logging helper with structured logging support
    /// </summary>
    public static class LogHelper
    {
        /// <summary>
        /// Log information with structured data
        /// </summary>
        public static void LogInfo<T>(
            ILogger<T> logger,
            string message,
            string operation,
            object? additionalData = null,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            var className = GetClassName(filePath);
            logger.LogInformation(
                "[{Operation}] {ClassName}.{MethodName} - {Message} {@Data}",
                operation, className, methodName, message, additionalData ?? new { });
        }

        /// <summary>
        /// Log warning with structured data
        /// </summary>
        public static void LogWarn<T>(
            ILogger<T> logger,
            string message,
            string operation,
            object? additionalData = null,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            var className = GetClassName(filePath);
            logger.LogWarning(
                "[{Operation}] {ClassName}.{MethodName} - {Message} {@Data}",
                operation, className, methodName, message, additionalData ?? new { });
        }

        /// <summary>
        /// Log error with exception details
        /// </summary>
        public static void LogError<T>(
            ILogger<T> logger,
            Exception ex,
            string message,
            string operation,
            object? additionalData = null,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            var className = GetClassName(filePath);
            logger.LogError(ex,
                "[{Operation}] {ClassName}.{MethodName} - {Message} | Exception: {ExceptionType} {@Data}",
                operation, className, methodName, message, ex.GetType().Name, additionalData ?? new { });
        }

        /// <summary>
        /// Log method entry with parameters
        /// </summary>
        public static void LogMethodEntry<T>(
            ILogger<T> logger,
            object? parameters = null,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            var className = GetClassName(filePath);
            logger.LogDebug(
                "→ ENTER {ClassName}.{MethodName} {@Parameters}",
                className, methodName, parameters ?? new { });
        }

        /// <summary>
        /// Log method exit with result
        /// </summary>
        public static void LogMethodExit<T>(
            ILogger<T> logger,
            object? result = null,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            var className = GetClassName(filePath);
            logger.LogDebug(
                "← EXIT {ClassName}.{MethodName} {@Result}",
                className, methodName, result ?? new { });
        }

        /// <summary>
        /// Log database operation
        /// </summary>
        public static void LogDbOperation<T>(
            ILogger<T> logger,
            string operation,
            string tableName,
            object? data = null,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            var className = GetClassName(filePath);
            logger.LogInformation(
                "[DB:{Operation}] {ClassName}.{MethodName} - Table: {TableName} {@Data}",
                operation, className, methodName, tableName, data ?? new { });
        }

        /// <summary>
        /// Log API request
        /// </summary>
        public static void LogApiRequest<T>(
            ILogger<T> logger,
            string endpoint,
            string method,
            object? requestData = null)
        {
            logger.LogInformation(
                "[API:REQUEST] {Method} {Endpoint} {@RequestData}",
                method, endpoint, requestData ?? new { });
        }

        /// <summary>
        /// Log API response
        /// </summary>
        public static void LogApiResponse<T>(
            ILogger<T> logger,
            string endpoint,
            string method,
            int statusCode,
            object? responseData = null,
            long? durationMs = null)
        {
            logger.LogInformation(
                "[API:RESPONSE] {Method} {Endpoint} - Status: {StatusCode}, Duration: {DurationMs}ms {@ResponseData}",
                method, endpoint, statusCode, durationMs ?? 0, responseData ?? new { });
        }

        /// <summary>
        /// Log validation error
        /// </summary>
        public static void LogValidationError<T>(
            ILogger<T> logger,
            string field,
            string error,
            object? value = null,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            var className = GetClassName(filePath);
            logger.LogWarning(
                "[VALIDATION] {ClassName}.{MethodName} - Field: {Field}, Error: {Error}, Value: {@Value}",
                className, methodName, field, error, value ?? new { });
        }

        /// <summary>
        /// Log performance metric
        /// </summary>
        public static void LogPerformance<T>(
            ILogger<T> logger,
            string operation,
            long durationMs,
            object? additionalData = null,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            var className = GetClassName(filePath);
            var logLevel = durationMs > 5000 ? LogLevel.Warning : LogLevel.Information;
            
            logger.Log(logLevel,
                "[PERFORMANCE] {ClassName}.{MethodName} - {Operation} took {DurationMs}ms {@Data}",
                className, methodName, operation, durationMs, additionalData ?? new { });
        }

        /// <summary>
        /// Extract class name from file path
        /// </summary>
        private static string GetClassName(string filePath)
        {
            return Path.GetFileNameWithoutExtension(filePath);
        }

        /// <summary>
        /// Create a performance tracker for measuring operation duration
        /// </summary>
        public static PerformanceTracker<T> TrackPerformance<T>(
            ILogger<T> logger,
            string operation,
            [CallerMemberName] string methodName = "",
            [CallerFilePath] string filePath = "")
        {
            return new PerformanceTracker<T>(logger, operation, methodName, filePath);
        }
    }

    /// <summary>
    /// Performance tracker for measuring operation duration
    /// </summary>
    public class PerformanceTracker<T> : IDisposable
    {
        private readonly ILogger<T> _logger;
        private readonly string _operation;
        private readonly string _methodName;
        private readonly string _className;
        private readonly Stopwatch _stopwatch;

        public PerformanceTracker(ILogger<T> logger, string operation, string methodName, string filePath)
        {
            _logger = logger;
            _operation = operation;
            _methodName = methodName;
            _className = Path.GetFileNameWithoutExtension(filePath);
            _stopwatch = Stopwatch.StartNew();
        }

        public void Dispose()
        {
            _stopwatch.Stop();
            LogHelper.LogPerformance(_logger, _operation, _stopwatch.ElapsedMilliseconds, 
                methodName: _methodName, filePath: _className + ".cs");
        }
    }
}
