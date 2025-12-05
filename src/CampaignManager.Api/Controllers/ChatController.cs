using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CampaignManager.Shared.DTOs;
using System.Collections.Concurrent;
using System.Security.Claims;

namespace CampaignManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ChatController : ControllerBase
{
    // In-memory storage for demo purposes
    // In production, use a database and SignalR for real-time messaging
    private static readonly ConcurrentDictionary<string, List<ChatMessageDto>> _messages = new();
    private static readonly ConcurrentDictionary<string, HashSet<Guid>> _readStatus = new();

    private Guid GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(userIdClaim, out var userId) ? userId : Guid.Empty;
    }

    private string GetCurrentUserName()
    {
        return User.FindFirst(ClaimTypes.Name)?.Value ?? "Unknown";
    }

    private string GetConversationKey(Guid user1, Guid user2)
    {
        // Always use same key regardless of who initiates
        var ids = new[] { user1, user2 }.OrderBy(x => x).ToArray();
        return $"{ids[0]}_{ids[1]}";
    }

    /// <summary>
    /// Send a chat message to another user
    /// </summary>
    [HttpPost("send")]
    public ActionResult<ApiResponse<ChatMessageDto>> SendMessage([FromBody] SendMessageRequest request)
    {
        try
        {
            var senderId = GetCurrentUserId();
            var senderName = GetCurrentUserName();

            var message = new ChatMessageDto
            {
                Id = Guid.NewGuid(),
                SenderId = senderId,
                SenderName = senderName,
                ReceiverId = request.ReceiverId,
                Message = request.Message,
                SentAt = DateTime.UtcNow
            };

            var key = GetConversationKey(senderId, request.ReceiverId);
            
            if (!_messages.ContainsKey(key))
            {
                _messages[key] = new List<ChatMessageDto>();
            }
            
            _messages[key].Add(message);

            // Mark as unread for receiver
            var unreadKey = $"unread_{request.ReceiverId}_{senderId}";
            if (!_readStatus.ContainsKey(unreadKey))
            {
                _readStatus[unreadKey] = new HashSet<Guid>();
            }
            _readStatus[unreadKey].Add(message.Id);

            return Ok(new ApiResponse<ChatMessageDto>
            {
                Success = true,
                Data = message
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new ApiResponse<ChatMessageDto>
            {
                Success = false,
                Message = ex.Message
            });
        }
    }

    /// <summary>
    /// Get chat messages with a specific user
    /// </summary>
    [HttpGet("messages/{userId}")]
    public ActionResult<ApiResponse<List<ChatMessageDto>>> GetMessages(Guid userId)
    {
        try
        {
            var currentUserId = GetCurrentUserId();
            var key = GetConversationKey(currentUserId, userId);

            var messages = _messages.ContainsKey(key) 
                ? _messages[key].OrderBy(m => m.SentAt).ToList() 
                : new List<ChatMessageDto>();

            return Ok(new ApiResponse<List<ChatMessageDto>>
            {
                Success = true,
                Data = messages
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new ApiResponse<List<ChatMessageDto>>
            {
                Success = false,
                Message = ex.Message
            });
        }
    }

    /// <summary>
    /// Get unread message count from a specific user
    /// </summary>
    [HttpGet("unread/{userId}")]
    public ActionResult<ApiResponse<int>> GetUnreadCount(Guid userId)
    {
        try
        {
            var currentUserId = GetCurrentUserId();
            var unreadKey = $"unread_{currentUserId}_{userId}";

            var count = _readStatus.ContainsKey(unreadKey) 
                ? _readStatus[unreadKey].Count 
                : 0;

            return Ok(new ApiResponse<int>
            {
                Success = true,
                Data = count
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new ApiResponse<int>
            {
                Success = false,
                Message = ex.Message
            });
        }
    }

    /// <summary>
    /// Mark messages from a user as read
    /// </summary>
    [HttpPost("mark-read/{userId}")]
    public ActionResult<ApiResponse<bool>> MarkAsRead(Guid userId)
    {
        try
        {
            var currentUserId = GetCurrentUserId();
            var unreadKey = $"unread_{currentUserId}_{userId}";

            if (_readStatus.ContainsKey(unreadKey))
            {
                _readStatus[unreadKey].Clear();
            }

            return Ok(new ApiResponse<bool>
            {
                Success = true,
                Data = true
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new ApiResponse<bool>
            {
                Success = false,
                Message = ex.Message
            });
        }
    }

    /// <summary>
    /// Get all conversations for current user
    /// </summary>
    [HttpGet("conversations")]
    public ActionResult<ApiResponse<List<ConversationDto>>> GetConversations()
    {
        try
        {
            var currentUserId = GetCurrentUserId();
            var conversations = new List<ConversationDto>();

            foreach (var kvp in _messages)
            {
                if (kvp.Key.Contains(currentUserId.ToString()))
                {
                    var lastMessage = kvp.Value.OrderByDescending(m => m.SentAt).FirstOrDefault();
                    if (lastMessage != null)
                    {
                        var otherUserId = lastMessage.SenderId == currentUserId 
                            ? lastMessage.ReceiverId 
                            : lastMessage.SenderId;
                        
                        var otherUserName = lastMessage.SenderId == currentUserId
                            ? "User" // In production, lookup user name
                            : lastMessage.SenderName;

                        var unreadKey = $"unread_{currentUserId}_{otherUserId}";
                        var unreadCount = _readStatus.ContainsKey(unreadKey) 
                            ? _readStatus[unreadKey].Count 
                            : 0;

                        conversations.Add(new ConversationDto
                        {
                            UserId = otherUserId,
                            UserName = otherUserName,
                            LastMessage = lastMessage.Message,
                            LastMessageAt = lastMessage.SentAt,
                            UnreadCount = unreadCount
                        });
                    }
                }
            }

            return Ok(new ApiResponse<List<ConversationDto>>
            {
                Success = true,
                Data = conversations.OrderByDescending(c => c.LastMessageAt).ToList()
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new ApiResponse<List<ConversationDto>>
            {
                Success = false,
                Message = ex.Message
            });
        }
    }
}

public class ConversationDto
{
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public string LastMessage { get; set; } = "";
    public DateTime LastMessageAt { get; set; }
    public int UnreadCount { get; set; }
}
