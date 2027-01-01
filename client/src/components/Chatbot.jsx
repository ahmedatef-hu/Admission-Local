import { useState, useRef, useEffect } from "react";
import { X, Send, MessageCircle, Loader2 } from "lucide-react";
import Button from "./ui/Button";
import Input from "./ui/Input";
import { Card, CardContent } from "./ui/Card";
import { chatWithBot } from "../utils/chatbotApi";

// Helper function to convert URLs to clickable links
const renderMessageWithLinks = (text) => {
  // Regex to match URLs
  const urlRegex = /(https?:\/\/[^\s]+)/g;
  const parts = text.split(urlRegex);

  return parts.map((part, index) => {
    if (part.match(urlRegex)) {
      return (
        <a
          key={index}
          href={part}
          target="_blank"
          rel="noopener noreferrer"
          className="underline font-semibold hover:opacity-80 transition-opacity inline-block"
          style={{ color: 'inherit' }}
          onClick={(e) => e.stopPropagation()}
        >
          {part}
        </a>
      );
    }
    return <span key={index}>{part}</span>;
  });
};

const Chatbot = ({ isOpen, onClose }) => {
  const [messages, setMessages] = useState([
    {
      role: "assistant",
      content:
        "مرحباً! أنا مساعد القبول لمدرسة السويدي الدولية للتكنولوجيا التطبيقيه والبرمجيات. كيف يمكنني مساعدتك؟\n\nHello! I'm the admission assistant for El Sewedy International School. How can I help you?",
    },
  ]);
  const [input, setInput] = useState("");
  const [isLoading, setIsLoading] = useState(false);
  const messagesEndRef = useRef(null);
  const inputRef = useRef(null);

  const scrollToBottom = () => {
    messagesEndRef.current?.scrollIntoView({ behavior: "smooth" });
  };

  useEffect(() => {
    scrollToBottom();
  }, [messages]);

  useEffect(() => {
    if (isOpen && inputRef.current) {
      inputRef.current.focus();
    }
  }, [isOpen]);

  const suggestedQuestions = [
    { ar: "كيف أقدم للمدرسة؟", en: "How can I apply?" },
    { ar: "ما هي التخصصات المتاحة؟", en: "What specializations are available?" },
    { ar: "ما هي مميزات المدرسة؟", en: "What are the school benefits?" },
    { ar: "أين موقع المدرسة؟", en: "Where is the school located?" },
  ];

  const handleSend = async () => {
    if (!input.trim() || isLoading) return;

    const userMessage = input.trim();
    setInput("");

    // Add user message
    const newMessages = [...messages, { role: "user", content: userMessage }];
    setMessages(newMessages);
    setIsLoading(true);

    try {
      // Prepare conversation history (exclude system message, limit to last 6 messages)
      const conversationHistory = newMessages
        .slice(-6)
        .map((msg) => ({
          role: msg.role,
          content: msg.content,
        }));

      const response = await chatWithBot(userMessage, conversationHistory);

      if (response.success) {
        setMessages([
          ...newMessages,
          { role: "assistant", content: response.response },
        ]);
      } else {
        setMessages([
          ...newMessages,
          {
            role: "assistant",
            content:
              response.error ||
              "عذراً، حدث خطأ. يرجى المحاولة مرة أخرى.\n\nSorry, an error occurred. Please try again.",
          },
        ]);
      }
    } catch {
      setMessages([
        ...newMessages,
        {
          role: "assistant",
          content:
            "عذراً، لا يمكنني الاتصال بالخدمة حالياً. يرجى المحاولة لاحقاً.\n\nSorry, I cannot connect to the service right now. Please try again later.",
        },
      ]);
    } finally {
      setIsLoading(false);
    }
  };

  const handleSuggestedQuestion = (question) => {
    setInput(question.ar + " / " + question.en);
    if (inputRef.current) {
      inputRef.current.focus();
    }
  };

  const handleKeyPress = (e) => {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      handleSend();
    }
  };

  const handleNewConversation = () => {
    setMessages([
      {
        role: "assistant",
        content:
          "مرحباً! أنا مساعد القبول لمدرسة السويدي الدولية. كيف يمكنني مساعدتك؟\n\nHello! I'm the admission assistant for El Sewedy International School. How can I help you?",
      },
    ]);
    setInput("");
  };

  if (!isOpen) return null;

  return (
    <div className="fixed bottom-4 right-4 w-[380px] max-w-[calc(100vw-2rem)] z-50 sm:w-[400px]">
      <Card className="shadow-2xl border-0 overflow-hidden">
        {/* Header */}
        <div className="bg-gradient-to-r from-[#ef3131] to-red-700 text-white p-4">
          <div className="flex items-center justify-between">
            <div className="flex items-center space-x-3 space-x-reverse">
              <div className="w-10 h-10 bg-white/20 rounded-full flex items-center justify-center">
                <MessageCircle className="w-6 h-6" />
              </div>
              <div>
                <h3 className="font-bold text-lg">مساعد القبول</h3>
                <p className="text-xs text-white/90">Admission Assistant</p>
              </div>
            </div>
            <button
              onClick={onClose}
              className="text-white hover:bg-white/20 rounded-full p-1 transition-colors"
            >
              <X className="w-5 h-5" />
            </button>
          </div>
        </div>

        {/* Messages */}
        <CardContent className="p-0">
          <div className="h-[400px] overflow-y-auto p-4 space-y-4 bg-gray-50">
            {messages.map((message, index) => (
              <div
                key={index}
                className={`flex ${message.role === "user" ? "justify-end" : "justify-start"}`}
              >
                <div
                  className={`max-w-[80%] rounded-2xl px-4 py-2 break-words overflow-hidden ${
                    message.role === "user"
                      ? "bg-[#ef3131] text-white"
                      : "bg-white text-gray-800 shadow-md border border-gray-100"
                  }`}
                  style={{ 
                    wordWrap: "break-word", 
                    overflowWrap: "break-word",
                    wordBreak: "break-word"
                  }}
                >
                  <p className="text-sm whitespace-pre-wrap leading-relaxed break-words overflow-wrap-anywhere">
                    {renderMessageWithLinks(message.content)}
                  </p>
                </div>
              </div>
            ))}

            {isLoading && (
              <div className="flex justify-start">
                <div className="bg-white text-gray-800 rounded-2xl px-4 py-3 shadow-md border border-gray-100">
                  <Loader2 className="w-5 h-5 animate-spin text-[#ef3131]" />
                </div>
              </div>
            )}

            <div ref={messagesEndRef} />
          </div>

          {/* Suggested Questions (show only at start) */}
          {messages.length === 1 && !isLoading && (
            <div className="p-4 bg-white border-t border-gray-100">
              <p className="text-xs text-gray-600 mb-2 font-semibold">
                أسئلة مقترحة / Suggested Questions:
              </p>
              <div className="space-y-2">
                {suggestedQuestions.map((q, index) => (
                  <button
                    key={index}
                    onClick={() => handleSuggestedQuestion(q)}
                    className="w-full text-left text-xs bg-gray-50 hover:bg-gray-100 text-gray-700 px-3 py-2 rounded-lg transition-colors border border-gray-200"
                  >
                    {q.ar} / {q.en}
                  </button>
                ))}
              </div>
            </div>
          )}

          {/* Input Area */}
          <div className="p-4 bg-white border-t border-gray-200">
            {messages.length > 2 && (
              <button
                onClick={handleNewConversation}
                className="text-xs text-[#ef3131] hover:underline mb-2"
              >
                بدء محادثة جديدة / New Conversation
              </button>
            )}
            <div className="flex space-x-2 space-x-reverse">
              <Input
                ref={inputRef}
                value={input}
                onChange={(e) => setInput(e.target.value)}
                onKeyPress={handleKeyPress}
                placeholder="اكتب سؤالك هنا... / Type your question..."
                disabled={isLoading}
                className="flex-1 text-sm"
                maxLength={1000}
              />
              <Button
                onClick={handleSend}
                disabled={!input.trim() || isLoading}
                className="bg-[#ef3131] hover:bg-red-700 text-white px-4 shrink-0"
              >
                {isLoading ? (
                  <Loader2 className="w-4 h-4 animate-spin" />
                ) : (
                  <Send className="w-4 h-4" />
                )}
              </Button>
            </div>
            <p className="text-xs text-gray-500 mt-2 text-center">
              للحصول على معلومات دقيقة، تواصل مع الإدارة
            </p>
          </div>
        </CardContent>
      </Card>
    </div>
  );
};

export default Chatbot;
