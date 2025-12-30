using Microsoft.AspNetCore.Mvc;
using System.Collections.Concurrent;
using UserManagementAPI.Models;

namespace UserManagementAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        // Thread-safe collection for better performance under concurrent access
        private static readonly ConcurrentDictionary<int, User> _users = new(
            new Dictionary<int, User>
            {
                [1] = new User { Id = 1, FirstName = "John", LastName = "Doe", Email = "john.doe@example.com", CreatedAt = DateTime.UtcNow },
                [2] = new User { Id = 2, FirstName = "Jane", LastName = "Smith", Email = "jane.smith@example.com", CreatedAt = DateTime.UtcNow }
            });

        private static int _nextId = 3; // Thread-safe ID counter
        private readonly ILogger<UsersController> _logger;

        public UsersController(ILogger<UsersController> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Get all users
        /// </summary>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public ActionResult<IEnumerable<User>> GetUsers()
        {
            try
            {
                _logger.LogInformation("Getting all users");
                var users = _users.Values.OrderBy(u => u.Id).ToList();
                return Ok(users);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while retrieving all users");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while processing your request" });
            }
        }

        /// <summary>
        /// Get a specific user by ID
        /// </summary>
        [HttpGet("{id}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public ActionResult<User> GetUser(int id)
        {
            try
            {
                _logger.LogInformation("Getting user with ID: {UserId}", id);

                // O(1) lookup with ConcurrentDictionary
                if (!_users.TryGetValue(id, out var user))
                {
                    _logger.LogWarning("User with ID {UserId} not found", id);
                    return NotFound(new { message = $"User with ID {id} not found" });
                }

                return Ok(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while retrieving user {UserId}", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while processing your request" });
            }
        }

        /// <summary>
        /// Create a new user
        /// </summary>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public ActionResult<User> CreateUser([FromBody] User user)
        {
            try
            {
                if (user == null)
                {
                    return BadRequest(new { message = "User data is required" });
                }

                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                _logger.LogInformation("Creating new user: {Email}", user.Email);

                // Check for duplicate email (case-insensitive)
                if (_users.Values.Any(u => u.Email.Equals(user.Email, StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.LogWarning("Attempt to create user with duplicate email: {Email}", user.Email);
                    return Conflict(new { message = "A user with this email already exists" });
                }

                // Thread-safe ID generation
                user.Id = Interlocked.Increment(ref _nextId) - 1;
                user.CreatedAt = DateTime.UtcNow;

                if (!_users.TryAdd(user.Id, user))
                {
                    _logger.LogError("Failed to add user with ID {UserId}", user.Id);
                    return StatusCode(StatusCodes.Status500InternalServerError,
                        new { message = "Failed to create user" });
                }

                _logger.LogInformation("Successfully created user with ID {UserId}", user.Id);
                return CreatedAtAction(nameof(GetUser), new { id = user.Id }, user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while creating user");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while processing your request" });
            }
        }

        /// <summary>
        /// Update an existing user
        /// </summary>
        [HttpPut("{id}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public ActionResult<User> UpdateUser(int id, [FromBody] User updatedUser)
        {
            try
            {
                if (updatedUser == null)
                {
                    return BadRequest(new { message = "User data is required" });
                }

                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                _logger.LogInformation("Updating user with ID: {UserId}", id);

                if (!_users.TryGetValue(id, out var user))
                {
                    _logger.LogWarning("User with ID {UserId} not found", id);
                    return NotFound(new { message = $"User with ID {id} not found" });
                }

                // Check for duplicate email (excluding current user)
                if (_users.Values.Any(u => u.Id != id && u.Email.Equals(updatedUser.Email, StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.LogWarning("Attempt to update user {UserId} with duplicate email: {Email}", id, updatedUser.Email);
                    return Conflict(new { message = "A user with this email already exists" });
                }

                // Update user properties while preserving Id and CreatedAt
                user.FirstName = updatedUser.FirstName;
                user.LastName = updatedUser.LastName;
                user.Email = updatedUser.Email;
                user.IsActive = updatedUser.IsActive;

                _logger.LogInformation("Successfully updated user with ID {UserId}", id);
                return Ok(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while updating user {UserId}", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while processing your request" });
            }
        }

        /// <summary>
        /// Delete a user
        /// </summary>
        [HttpDelete("{id}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public ActionResult DeleteUser(int id)
        {
            try
            {
                _logger.LogInformation("Deleting user with ID: {UserId}", id);

                if (!_users.TryRemove(id, out var user))
                {
                    _logger.LogWarning("User with ID {UserId} not found", id);
                    return NotFound(new { message = $"User with ID {id} not found" });
                }

                _logger.LogInformation("Successfully deleted user with ID {UserId}", id);
                return NoContent();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while deleting user {UserId}", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while processing your request" });
            }
        }
    }
}
