using System.Net;

namespace UserManagementAPI.Middleware
{
    /// <summary>
    /// Middleware that validates authentication tokens from incoming requests
    /// </summary>
    public class TokenValidationMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<TokenValidationMiddleware> _logger;
        private readonly HashSet<string> _validTokens;

        public TokenValidationMiddleware(RequestDelegate next, ILogger<TokenValidationMiddleware> logger)
        {
            _next = next;
            _logger = logger;

            // Initialize with some valid tokens (in production, these would come from a database or configuration)
            _validTokens = new HashSet<string>
            {
                "demo-token-123",
                "test-token-456",
                "admin-token-789"
            };
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Skip token validation for health check and Swagger endpoints
            var path = context.Request.Path.Value?.ToLower() ?? string.Empty;

            if (path.StartsWith("/health") ||
                path.StartsWith("/swagger") ||
                path.StartsWith("/api-docs") ||
                path == "/")
            {
                await _next(context);
                return;
            }

            // Extract token from Authorization header
            if (!context.Request.Headers.TryGetValue("Authorization", out var authHeader))
            {
                _logger.LogWarning("Request to {Path} denied: Missing Authorization header", context.Request.Path);
                await ReturnUnauthorized(context, "Missing Authorization header");
                return;
            }

            var token = authHeader.ToString();

            // Handle Bearer token format
            if (token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                token = token.Substring("Bearer ".Length).Trim();
            }

            // Validate token
            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning("Request to {Path} denied: Empty token", context.Request.Path);
                await ReturnUnauthorized(context, "Invalid token format");
                return;
            }

            if (!IsValidToken(token))
            {
                _logger.LogWarning("Request to {Path} denied: Invalid token '{Token}'", context.Request.Path, token);
                await ReturnUnauthorized(context, "Invalid or expired token");
                return;
            }

            // Token is valid, log and continue
            _logger.LogInformation("Request to {Path} authorized with valid token", context.Request.Path);

            // Store token in HttpContext items for potential use in controllers
            context.Items["AuthToken"] = token;

            await _next(context);
        }

        /// <summary>
        /// Validates if the provided token exists in the valid tokens collection
        /// In production, this would check against a database, JWT validation, or external auth service
        /// </summary>
        private bool IsValidToken(string token)
        {
            return _validTokens.Contains(token);
        }

        /// <summary>
        /// Returns a 401 Unauthorized response with error details
        /// </summary>
        private async Task ReturnUnauthorized(HttpContext context, string message)
        {
            context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
            context.Response.ContentType = "application/json";

            var errorResponse = new
            {
                statusCode = 401,
                message = message,
                timestamp = DateTime.UtcNow,
                path = context.Request.Path.Value
            };

            await context.Response.WriteAsJsonAsync(errorResponse);
        }
    }
}
