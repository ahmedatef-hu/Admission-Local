using Microsoft.AspNetCore.Mvc;
using SchoolAdmission.DTOs;
using SchoolAdmission.Services;
using Microsoft.AspNetCore.RateLimiting;

namespace SchoolAdmission.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ChatbotController : ControllerBase
{
    private readonly ChatbotService _chatbotService;
    private readonly ILogger<ChatbotController> _logger;

    public ChatbotController(ChatbotService chatbotService, ILogger<ChatbotController> logger)
    {
        _chatbotService = chatbotService;
        _logger = logger;
    }

    [HttpPost("chat")]
    [EnableRateLimiting("PublicApi")]
    public async Task<IActionResult> Chat([FromBody] ChatMessageDTO chatMessage)
    {
        try
        {
            // Validate input
            if (string.IsNullOrWhiteSpace(chatMessage.Message))
            {
                return BadRequest(new ChatResponseDTO
                {
                    Success = false,
                    Error = "Message cannot be empty"
                });
            }

            // Limit message length
            if (chatMessage.Message.Length > 1000)
            {
                return BadRequest(new ChatResponseDTO
                {
                    Success = false,
                    Error = "Message is too long. Please keep it under 1000 characters."
                });
            }

            // Get response from chatbot service
            var response = await _chatbotService.GetChatResponseAsync(chatMessage);

            if (!response.Success)
            {
                return Ok(response); // Return error in standard format
            }

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing chat request");
            return StatusCode(500, new ChatResponseDTO
            {
                Success = false,
                Error = "An unexpected error occurred. Please try again later."
            });
        }
    }
}
