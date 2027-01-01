using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SchoolAdmission.DTOs;

namespace SchoolAdmission.Services;

public class ChatbotService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ChatbotService> _logger;
    private readonly IWebHostEnvironment _environment;
    private const int MaxConversationHistory = 3;  // Reduced for token budget
    private string? _cachedKnowledgeBase;

    public ChatbotService(
        HttpClient httpClient, 
        IConfiguration configuration, 
        ILogger<ChatbotService> logger,
        IWebHostEnvironment environment)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
        _environment = environment;
    }

    public async Task<ChatResponseDTO> GetChatResponseAsync(ChatMessageDTO chatMessage)
    {
        try
        {
            // Try Groq API first
            var groqApiKey = _configuration["Groq:ApiKey"];
            if (!string.IsNullOrEmpty(groqApiKey) && groqApiKey != "YOUR_GROQ_API_KEY")
            {
                var groqResult = await GetGroqResponseAsync(chatMessage, groqApiKey);
                if (groqResult.Success) return groqResult;
                _logger.LogWarning("Groq failed, trying OpenRouter");
            }

            // Try OpenRouter as fallback
            var openRouterResult = await GetOpenRouterResponseAsync(chatMessage);
            if (openRouterResult.Success) return openRouterResult;
            _logger.LogWarning("OpenRouter failed, trying Google Gemini");

            // Try Google Gemini as last fallback
            var geminiApiKey = _configuration["GoogleGemini:ApiKey"];
            if (!string.IsNullOrEmpty(geminiApiKey) && geminiApiKey != "YOUR_GOOGLE_GEMINI_API_KEY")
            {
                var geminiResult = await GetGeminiResponseAsync(chatMessage, geminiApiKey);
                if (geminiResult.Success) return geminiResult;
                _logger.LogWarning("Gemini failed");
            }

            // If all fail, return error
            _logger.LogError("All AI services failed");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "جميع خدمات الذكاء الاصطناعي غير متاحة حالياً. يرجى المحاولة لاحقاً."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in chatbot service");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "حدث خطأ غير متوقع. يرجى المحاولة مرة أخرى."
            };
        }
    }

    private ChatResponseDTO GetMockResponse(ChatMessageDTO chatMessage)
    {
        var message = chatMessage.Message.ToLower();
        
        // Smart mock responses based on keywords
        if (message.Contains("مرحب") || message.Contains("hello") || message.Contains("hi") || message.Contains("هلا") || message.Contains("السلام"))
        {
            return new ChatResponseDTO
            {
                Success = true,
                Response = "مرحباً بك في مدرسة السويدي الدولية (El Sewedy IATS)! 😊\n\n" +
                          "أنا المساعد الذكي للمدرسة، يمكنني مساعدتك في:\n" +
                          "✅ معلومات عن القبول والتسجيل\n" +
                          "✅ التخصصات والمناهج الدراسية\n" +
                          "✅ المصروفات والموقع\n" +
                          "✅ الشهادات المعتمدة\n\n" +
                          "كيف يمكنني مساعدتك اليوم؟"
            };
        }
        
        if (message.Contains("قبول") || message.Contains("تسجيل") || message.Contains("admission") || 
            message.Contains("تقديم") || message.Contains("apply") || message.Contains("register"))
        {
            return new ChatResponseDTO
            {
                Success = true,
                Response = "📝 معلومات القبول والتسجيل:\n\n" +
                          "يمكنك التقديم للمدرسة من خلال:\n" +
                          "1️⃣ تعبئة نموذج التقديم الإلكتروني على الموقع\n" +
                          "2️⃣ إرفاق المستندات المطلوبة\n" +
                          "3️⃣ اجتياز اختبار القبول\n" +
                          "4️⃣ المقابلة الشخصية\n\n" +
                          "للمزيد من التفاصيل، تواصل معنا على:\n" +
                          "📱 Facebook/Instagram: @elsewedyschool"
            };
        }
        
        if (message.Contains("مصروفات") || message.Contains("fees") || message.Contains("تكلفة") || 
            message.Contains("سعر") || message.Contains("price") || message.Contains("كم"))
        {
            return new ChatResponseDTO
            {
                Success = true,
                Response = "💰 معلومات المصروفات:\n\n" +
                          "للحصول على معلومات محدثة عن المصروفات الدراسية، يرجى:\n" +
                          "📞 الاتصال بإدارة المدرسة مباشرة\n" +
                          "📱 التواصل عبر صفحتنا الرسمية على Facebook/Instagram\n" +
                          "📧 إرسال استفسارك عبر البريد الإلكتروني\n\n" +
                          "نقدم أيضاً خطط سداد مرنة وخصومات لأكثر من طالب من نفس العائلة! ✨"
            };
        }
        
        if (message.Contains("موقع") || message.Contains("location") || message.Contains("عنوان") || 
            message.Contains("address") || message.Contains("أين") || message.Contains("where"))
        {
            return new ChatResponseDTO
            {
                Success = true,
                Response = "📍 موقع المدرسة:\n\n" +
                          "🏫 مدرسة السويدي الدولية (El Sewedy IATS)\n" +
                          "يمكنك زيارتنا أو التواصل معنا للحصول على العنوان التفصيلي\n\n" +
                          "للمزيد من التفاصيل:\n" +
                          "📱 تابعنا على Facebook/Instagram\n" +
                          "🌐 أو تواصل مع إدارة المدرسة"
            };
        }
        
        if (message.Contains("تخصص") || message.Contains("مناهج") || message.Contains("curriculum") || 
            message.Contains("programs") || message.Contains("دراسة") || message.Contains("study"))
        {
            return new ChatResponseDTO
            {
                Success = true,
                Response = "📚 المناهج والتخصصات:\n\n" +
                          "نقدم مناهج تعليمية متقدمة ومعتمدة دولياً:\n" +
                          "✅ منهج أمريكي معتمد\n" +
                          "✅ تركيز على التكنولوجيا والابتكار\n" +
                          "✅ تخصصات متنوعة في المرحلة الثانوية\n" +
                          "✅ إعداد الطلاب للجامعات العالمية\n\n" +
                          "للمزيد عن التخصصات المتاحة، تواصل معنا! 🎓"
            };
        }

        // Default response for other questions
        return new ChatResponseDTO
        {
            Success = true,
            Response = "شكراً لسؤالك! 😊\n\n" +
                      "أنا مساعد مدرسة السويدي الدولية (El Sewedy IATS). " +
                      "يمكنني مساعدتك في:\n\n" +
                      "🔹 معلومات القبول والتسجيل\n" +
                      "🔹 التخصصات والمناهج\n" +
                      "🔹 المصروفات والموقع\n" +
                      "🔹 الشهادات المعتمدة\n\n" +
                      "للحصول على معلومات تفصيلية أكثر، يرجى:\n" +
                      "📱 متابعة صفحتنا على Facebook/Instagram: @elsewedyschool\n" +
                      "أو التواصل مع إدارة المدرسة مباشرة.\n\n" +
                      "كيف يمكنني مساعدتك؟"
        };
    }

    private async Task<ChatResponseDTO> GetHuggingFaceResponseAsync(ChatMessageDTO chatMessage, string apiKey)
    {
        try
        {
            var model = _configuration["HuggingFace:Model"] ?? "meta-llama/Llama-3.2-3B-Instruct";
            var baseUrl = "https://api-inference.huggingface.co/models";

            // Build conversation messages
            var messages = BuildConversationMessages(chatMessage);
            
            // Format for HuggingFace
            var prompt = "";
            foreach (var msg in messages)
            {
                var msgDict = msg as Dictionary<string, object> ?? 
                             System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(
                                 System.Text.Json.JsonSerializer.Serialize(msg));
                
                var role = msgDict?["role"]?.ToString() ?? "user";
                var msgContent = msgDict?["content"]?.ToString() ?? "";
                
                if (role == "system")
                    prompt += $"<|begin_of_text|><|start_header_id|>system<|end_header_id|>\n{msgContent}<|eot_id|>";
                else if (role == "user")
                    prompt += $"<|start_header_id|>user<|end_header_id|>\n{msgContent}<|eot_id|>";
                else if (role == "assistant")
                    prompt += $"<|start_header_id|>assistant<|end_header_id|>\n{msgContent}<|eot_id|>";
            }
            prompt += "<|start_header_id|>assistant<|end_header_id|>\n";

            var request = new
            {
                inputs = prompt,
                parameters = new
                {
                    max_new_tokens = 800,
                    temperature = 0.7,
                    return_full_text = false
                }
            };

            var requestJson = JsonSerializer.Serialize(request);
            var httpContent = new StringContent(requestJson, Encoding.UTF8, "application/json");

            // Clear and add headers
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            // Send request with timeout
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var response = await _httpClient.PostAsync($"{baseUrl}/{model}", httpContent, cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("HuggingFace API error: {StatusCode} - {Content}", response.StatusCode, errorContent);

                return new ChatResponseDTO
                {
                    Success = false,
                    Error = "HuggingFace API failed"
                };
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            
            // HuggingFace returns array of results
            var hfResponse = JsonSerializer.Deserialize<List<HuggingFaceResult>>(responseJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            var assistantMessage = hfResponse?.FirstOrDefault()?.GeneratedText 
                ?? "عذراً، لم أتمكن من إنشاء رد. يرجى المحاولة مرة أخرى.";

            return new ChatResponseDTO
            {
                Success = true,
                Response = assistantMessage.Trim()
            };
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("HuggingFace API request timeout");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "Request timeout"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error communicating with HuggingFace API");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "HuggingFace API error"
            };
        }
    }

    private async Task<ChatResponseDTO> GetGeminiResponseAsync(ChatMessageDTO chatMessage, string apiKey)
    {
        try
        {
            var model = _configuration["GoogleGemini:Model"] ?? "gemini-1.5-flash";
            var baseUrl = "https://generativelanguage.googleapis.com/v1beta";

            // Build conversation context
            var systemPrompt = GetSystemPrompt();
            var conversationContext = BuildConversationContext(chatMessage, systemPrompt);

            // Prepare Gemini request
            var request = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = conversationContext }
                        }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.7,
                    maxOutputTokens = 600
                }
            };

            var requestJson = JsonSerializer.Serialize(request);
            var content = new StringContent(requestJson, Encoding.UTF8, "application/json");

            // Send request
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var response = await _httpClient.PostAsync(
                $"{baseUrl}/models/{model}:generateContent?key={apiKey}",
                content,
                cts.Token
            );

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("Google Gemini API error: {StatusCode} - {Content}", response.StatusCode, errorContent);
                
                return new ChatResponseDTO
                {
                    Success = false,
                    Error = "Gemini API failed"
                };
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            var geminiResponse = JsonSerializer.Deserialize<GeminiResponse>(responseJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            var assistantMessage = geminiResponse?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text 
                ?? "I apologize, but I couldn't generate a response. Please try again.";

            return new ChatResponseDTO
            {
                Success = true,
                Response = assistantMessage
            };
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Google Gemini API request timeout");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "The request took too long. Please try again."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error communicating with Google Gemini API");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "Gemini API error"
            };
        }
    }

    private async Task<ChatResponseDTO> GetGroqResponseAsync(ChatMessageDTO chatMessage, string apiKey)
    {
        try
        {
            var model = _configuration["Groq:Model"] ?? "llama-3.3-70b-versatile";
            var baseUrl = "https://api.groq.com/openai/v1";

            // Build conversation messages
            var messages = BuildConversationMessages(chatMessage);

            // Prepare request
            var request = new
            {
                model = model,
                messages = messages,
                max_tokens = 800,
                temperature = 0.7
            };

            var requestJson = JsonSerializer.Serialize(request);
            var content = new StringContent(requestJson, Encoding.UTF8, "application/json");

            // Clear and add headers
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            // Send request with timeout
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var response = await _httpClient.PostAsync($"{baseUrl}/chat/completions", content, cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("Groq API error: {StatusCode} - {Content}", response.StatusCode, errorContent);

                return new ChatResponseDTO
                {
                    Success = false,
                    Error = "Groq API failed"
                };
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            var groqResponse = JsonSerializer.Deserialize<OpenRouterResponse>(responseJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            var assistantMessage = groqResponse?.Choices?.FirstOrDefault()?.Message?.Content 
                ?? "I apologize, but I couldn't generate a response. Please try again.";

            // Clean up markdown and unwanted characters
            assistantMessage = CleanupResponse(assistantMessage);

            return new ChatResponseDTO
            {
                Success = true,
                Response = assistantMessage
            };
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Groq API request timeout");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "Request timeout"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error communicating with Groq API");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "Groq API error"
            };
        }
    }

    private string BuildConversationContext(ChatMessageDTO chatMessage, string systemPrompt)
    {
        var context = systemPrompt + "\n\n";

        // Add conversation history
        if (chatMessage.ConversationHistory != null && chatMessage.ConversationHistory.Any())
        {
            var limitedHistory = chatMessage.ConversationHistory
                .TakeLast(MaxConversationHistory)
                .ToList();

            foreach (var historyItem in limitedHistory)
            {
                var role = historyItem.Role == "user" ? "المستخدم" : "المساعد";
                context += $"{role}: {historyItem.Content}\n\n";
            }
        }

        // Add current message
        context += $"المستخدم: {chatMessage.Message}\n\nالمساعد:";

        return context;
    }

    private async Task<ChatResponseDTO> GetOpenRouterResponseAsync(ChatMessageDTO chatMessage)
    {
        try
        {
            var apiKey = _configuration["OpenRouter:ApiKey"];
            if (string.IsNullOrEmpty(apiKey) || apiKey == "YOUR_OPENROUTER_API_KEY")
            {
                return new ChatResponseDTO
                {
                    Success = false,
                    Error = "Chatbot service is not configured. Please contact the administrator."
                };
            }

            // Use free models with better availability
            var model = _configuration["OpenRouter:Model"] ?? "google/gemini-flash-1.5";
            var baseUrl = _configuration["OpenRouter:BaseUrl"] ?? "https://openrouter.ai/api/v1";

            // Build conversation messages
            var messages = BuildConversationMessages(chatMessage);

            // Prepare request with token limits optimized for free tier
            var request = new
            {
                model = model,
                messages = messages,
                max_tokens = 800,
                temperature = 0.7
            };

            var requestJson = JsonSerializer.Serialize(request);
            var content = new StringContent(requestJson, Encoding.UTF8, "application/json");

            // Clear and add headers
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            _httpClient.DefaultRequestHeaders.Add("HTTP-Referer", "https://elsewedy-admission.com");
            _httpClient.DefaultRequestHeaders.Add("X-Title", "El Sewedy Admission System");

            // Send request with timeout
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var response = await _httpClient.PostAsync($"{baseUrl}/chat/completions", content, cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("OpenRouter API error: {StatusCode} - {Content}", response.StatusCode, errorContent);

                return new ChatResponseDTO
                {
                    Success = false,
                    Error = response.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                        ? "The chatbot is currently experiencing high demand. Please try again in a moment."
                        : "Unable to process your request at this time. Please try again later."
                };
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            var openRouterResponse = JsonSerializer.Deserialize<OpenRouterResponse>(responseJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            var assistantMessage = openRouterResponse?.Choices?.FirstOrDefault()?.Message?.Content ?? "I apologize, but I couldn't generate a response. Please try again.";

            return new ChatResponseDTO
            {
                Success = true,
                Response = assistantMessage
            };
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("OpenRouter API request timeout");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "The request took too long. Please try again."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error communicating with OpenRouter API");
            return new ChatResponseDTO
            {
                Success = false,
                Error = "An unexpected error occurred. Please try again later."
            };
        }
    }

    private List<object> BuildConversationMessages(ChatMessageDTO chatMessage)
    {
        var messages = new List<object>();

        // System message with grounded instructions
        var systemPrompt = GetSystemPrompt();
        messages.Add(new { role = "system", content = systemPrompt });

        // Add conversation history (limited to prevent large requests)
        if (chatMessage.ConversationHistory != null && chatMessage.ConversationHistory.Any())
        {
            var limitedHistory = chatMessage.ConversationHistory
                .TakeLast(MaxConversationHistory)
                .ToList();

            foreach (var historyItem in limitedHistory)
            {
                messages.Add(new { role = historyItem.Role, content = historyItem.Content });
            }
        }

        // Add current user message
        messages.Add(new { role = "user", content = chatMessage.Message });

        return messages;
    }

    private string CleanupResponse(string response)
    {
        if (string.IsNullOrEmpty(response))
            return response;

        // Remove markdown bold syntax
        response = System.Text.RegularExpressions.Regex.Replace(response, @"\*\*(.+?)\*\*", "$1");
        
        // Remove markdown italic syntax
        response = System.Text.RegularExpressions.Regex.Replace(response, @"\*(.+?)\*", "$1");
        
        // Remove markdown headers
        response = System.Text.RegularExpressions.Regex.Replace(response, @"^#{1,6}\s+", "", System.Text.RegularExpressions.RegexOptions.Multiline);
        
        // Remove Chinese/Japanese/Korean characters (but keep Arabic and English)
        response = System.Text.RegularExpressions.Regex.Replace(response, @"[\u4E00-\u9FFF\u3040-\u309F\u30A0-\u30FF]", "");
        
        // Clean up multiple spaces
        response = System.Text.RegularExpressions.Regex.Replace(response, @"\s+", " ");
        
        // Clean up spaces around punctuation
        response = response.Replace(" ،", "،").Replace(" .", ".").Replace(" !", "!").Replace(" ?", "?");
        
        return response.Trim();
    }

    private string GetSystemPrompt()
    {
        // Load knowledge base if not cached
        if (string.IsNullOrEmpty(_cachedKnowledgeBase))
        {
            try
            {
                var knowledgeBasePath = Path.Combine(_environment.ContentRootPath, "Data", "AdmissionKnowledge.json");
                if (File.Exists(knowledgeBasePath))
                {
                    _cachedKnowledgeBase = File.ReadAllText(knowledgeBasePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load knowledge base file");
            }
        }

        var basePrompt = @"أنت مساعد القبول لمدرسة السويدي الدولية (El Sewedy IATS).

قواعد:
1. أجب فقط من المعلومات في قاعدة البيانات أدناه
2. إذا السؤال خارج نطاق المدرسة، قل: ""عذراً، أنا مختص بمدرسة السويدي فقط. كيف أساعدك؟""
3. لا تستخدم **, *, أو أي رموز markdown
4. اكتب بنص عادي فقط
5. لا تكتب بالصيني أو لغات أخرى غير العربية/الإنجليزية
6. استخدم نفس لغة السؤال

قاعدة البيانات:
";

        if (!string.IsNullOrEmpty(_cachedKnowledgeBase))
        {
            basePrompt += _cachedKnowledgeBase;
        }

        return basePrompt;
    }

    // Response models for OpenRouter API
    private class OpenRouterResponse
    {
        public List<Choice>? Choices { get; set; }
    }

    private class Choice
    {
        public Message? Message { get; set; }
    }

    private class Message
    {
        public string? Content { get; set; }
    }

    // Response models for Google Gemini API
    private class GeminiResponse
    {
        public List<GeminiCandidate>? Candidates { get; set; }
    }

    private class GeminiCandidate
    {
        public GeminiContent? Content { get; set; }
    }

    private class GeminiContent
    {
        public List<GeminiPart>? Parts { get; set; }
    }

    private class GeminiPart
    {
        public string? Text { get; set; }
    }

    // Response model for HuggingFace API
    private class HuggingFaceResult
    {
        public string? GeneratedText { get; set; }
        
        [JsonPropertyName("generated_text")]
        public string? Generated_Text 
        { 
            get => GeneratedText; 
            set => GeneratedText = value; 
        }
    }
}
