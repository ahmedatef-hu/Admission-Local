import { MessageCircle } from "lucide-react";

const ChatbotButton = ({ onClick }) => {
  return (
    <button
      onClick={onClick}
      className="fixed bottom-6 right-6 bg-gradient-to-r from-[#ef3131] to-red-700 text-white p-4 rounded-full shadow-2xl hover:shadow-[0_0_30px_rgba(239,49,49,0.5)] transition-all duration-300 hover:scale-110 z-40 group"
      aria-label="Open chatbot"
    >
      <MessageCircle className="w-6 h-6 group-hover:rotate-12 transition-transform" />
      <span className="absolute -top-1 -right-1 w-3 h-3 bg-green-400 rounded-full animate-pulse"></span>
    </button>
  );
};

export default ChatbotButton;
