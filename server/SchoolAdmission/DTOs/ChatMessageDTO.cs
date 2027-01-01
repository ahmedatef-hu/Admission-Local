namespace SchoolAdmission.DTOs;

public class ChatMessageDTO
{
    public string Message { get; set; } = string.Empty;
    public List<ChatHistoryItemDTO>? ConversationHistory { get; set; }
}

public class ChatHistoryItemDTO
{
    public string Role { get; set; } = string.Empty; // "user" or "assistant"
    public string Content { get; set; } = string.Empty;
}

public class ChatResponseDTO
{
    public string Response { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? Error { get; set; }
}
