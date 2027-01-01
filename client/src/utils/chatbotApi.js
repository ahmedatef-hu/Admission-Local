import api from "./api";

/**
 * Send a message to the chatbot and get a response
 * @param {string} message - The user's message
 * @param {Array} conversationHistory - Previous messages in the conversation
 * @returns {Promise<{success: boolean, response?: string, error?: string}>}
 */
export const chatWithBot = async (message, conversationHistory = []) => {
  try {
    const response = await api.post("/Chatbot/chat", {
      message,
      conversationHistory,
    });

    return response.data;
  } catch (error) {
    console.error("Chatbot API error:", error);

    // Handle different error scenarios
    if (error.response) {
      // Server responded with error status
      const errorData = error.response.data;
      return {
        success: false,
        error:
          errorData.error ||
          errorData.message ||
          "حدث خطأ في الاتصال بالخادم / Server connection error",
      };
    } else if (error.request) {
      // Request made but no response
      return {
        success: false,
        error:
          "لا يمكن الاتصال بالخادم. تحقق من الاتصال بالإنترنت / Cannot connect to server. Check your internet connection",
      };
    } else {
      // Something else happened
      return {
        success: false,
        error: "حدث خطأ غير متوقع / An unexpected error occurred",
      };
    }
  }
};
