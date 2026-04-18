using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Repos;
using Microsoft.Data.SqlClient;

namespace store_app_apis.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DiagnosticsController : ControllerBase
    {
        private readonly StoreAppContext context;
        private readonly ILogger<DiagnosticsController> logger;

        public DiagnosticsController(StoreAppContext context, ILogger<DiagnosticsController> logger)
        {
            this.context = context;
            this.logger = logger;
        }

        /// <summary>
        /// Test database connectivity
        /// Endpoint: GET /api/diagnostics/dbconnection
        /// </summary>
        [HttpGet("dbconnection")]
        public async Task<IActionResult> TestDatabaseConnection()
        {
            logger.LogInformation("Database connection test requested");
            
            try
            {
                // Try to ping the database
                var canConnect = await context.Database.CanConnectAsync();
                
                if (canConnect)
                {
                    logger.LogInformation("✅ Database connection successful");
                    
                    // Get server info
                    var serverVersion = context.Database.ExecuteSql($"SELECT @@VERSION");
                    
                    return Ok(new
                    {
                        status = "success",
                        message = "Database connection successful",
                        timestamp = DateTime.UtcNow,
                        environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown"
                    });
                }
                else
                {
                    logger.LogError("❌ Cannot connect to database");
                    return StatusCode(503, new
                    {
                        status = "error",
                        message = "Cannot connect to database",
                        error = "Database connection returned false"
                    });
                }
            }
            catch (SqlException sqlEx)
            {
                logger.LogError($"SQL Error: {sqlEx.Number} - {sqlEx.Message}");
                
                return StatusCode(503, new
                {
                    status = "sql_error",
                    message = sqlEx.Message,
                    errorNumber = sqlEx.Number,
                    errorState = sqlEx.State,
                    help = GetSqlErrorHelp(sqlEx.Number)
                });
            }
            catch (Exception ex)
            {
                logger.LogError($"General Error: {ex.GetType().Name} - {ex.Message}");
                
                return StatusCode(500, new
                {
                    status = "error",
                    errorType = ex.GetType().Name,
                    message = ex.Message,
                    innerException = ex.InnerException?.Message
                });
            }
        }

        /// <summary>
        /// Get environment and configuration info (for debugging)
        /// Endpoint: GET /api/diagnostics/config
        /// </summary>
        [HttpGet("config")]
        public IActionResult GetConfiguration()
        {
            var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown";
            var isDevelopment = environment == "Development";
            
            return Ok(new
            {
                environment,
                isDevelopment,
                timestamp = DateTime.UtcNow,
                machineName = Environment.MachineName
            });
        }

        private string GetSqlErrorHelp(int errorNumber)
        {
            return errorNumber switch
            {
                40 => "Named Pipes Provider error - Try using TCP protocol instead. Connection string should start with 'Server=tcp:'",
                18456 => "Login failed - Verify username and password are correct",
                40615 => "Could not find service - Database server may be down or hostname is incorrect",
                -2 => "Timeout - Connection took too long. Try increasing 'Connection Timeout' value",
                53 => "Named Pipes Provider: Could not open connection - Network path not found",
                _ => "Check SQL Server configuration and network connectivity"
            };
        }
    }
}
