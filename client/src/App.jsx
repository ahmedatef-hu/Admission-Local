import { useState, lazy, Suspense } from "react";
import {
  BrowserRouter as Router,
  Routes,
  Route,
  Navigate,
  useLocation,
} from "react-router-dom";
import { AuthProvider } from "./context/AuthContext";
import ProtectedStaffRoute from "./components/ProtectedStaffRoute";
import { STAFF_ROLES } from "./utils/staffAuth";

// ── Static imports: lightweight public pages loaded on every visit ──────────
import HomePage from "./pages/HomePage";
import ApplyOptionsPage from "./pages/ApplyOptionsPage";
import VerifyStudentPage from "./pages/VerifyStudentPage";
import ContactPage from "./pages/ContactPage";
import AdminLoginPage from "./pages/AdminLoginPage";
import ScrollToTop from "./components/ScrollToTop";
import Chatbot from "./components/Chatbot";
import ChatbotButton from "./components/ChatbotButton";

// ── Lazy imports: heavy pages split into separate chunks ─────────────────────
const StudentPortalPage       = lazy(() => import("./pages/StudentPortalPage"));
const CheckNationalIdPage     = lazy(() => import("./pages/CheckNationalIdPage"));
const CompleteStudentInfoPage = lazy(() => import("./pages/CompleteStudentInfoPage"));
const ExamPage                = lazy(() => import("./pages/ExamPage"));
const GetExamPage             = lazy(() => import("./pages/GetExamPage"));
const ExamCompletedPage       = lazy(() => import("./pages/ExamCompletedPage"));
const ApplyPage               = lazy(() => import("./pages/ApplyPage"));

// Staff pages (heaviest – contain ag-grid + recharts)
const AdminDashboardPage      = lazy(() => import("./pages/AdminDashboardPage"));
const BoardDashboardPage      = lazy(() => import("./pages/BoardDashboardPage"));
const SuperAdminDashboardPage = lazy(() => import("./pages/SuperAdminDashboardPage"));
const StaffAdminSearchPage    = lazy(() => import("./pages/StudentAffairSearchPage"));
const StaffAdminEditPage      = lazy(() => import("./pages/StudentAffairEditPage"));
const RegisterStudentPage     = lazy(() => import("./pages/RegisterStudentPage"));
const ExcelUploadPage         = lazy(() => import("./pages/ExcelUploadPage"));

// Student flow pages
const StudentRegistrationPage = lazy(() => import("./pages/StudentRegistrationPage"));
const StudentStatusPage       = lazy(() => import("./pages/StudentStatusPage"));
const StudentCompleteDataPage = lazy(() => import("./pages/StudentCompleteDataPage"));

// Minimal full-screen spinner shown while a lazy chunk is loading
const PageLoader = () => (
  <div className="min-h-screen flex items-center justify-center bg-gray-50">
    <div className="h-10 w-10 rounded-full border-4 border-[#ef3131] border-t-transparent animate-spin" />
  </div>
);

const GlobalChatbot = ({ isOpen, onOpen, onClose }) => {
  const { pathname } = useLocation();

  if (pathname === "/student-status" || pathname === "/student-complete-data") {
    return null;
  }

  return (
    <>
      <ChatbotButton onClick={onOpen} />
      <Chatbot isOpen={isOpen} onClose={onClose} />
    </>
  );
};

function App() {
  const [isChatbotOpen, setIsChatbotOpen] = useState(false);

  return (
    <AuthProvider>
      <Router>
        <ScrollToTop />
        <div className="App">
          <Suspense fallback={<PageLoader />}>
            <Routes>
              <Route path="/" element={<HomePage />} />
              <Route path="/home" element={<Navigate to="/" replace />} />
              <Route path="/apply-options" element={<ApplyOptionsPage />} />
              <Route path="/verify-student" element={<VerifyStudentPage />} />
              <Route path="/student-portal" element={<StudentPortalPage />} />
              <Route path="/check-national-id" element={<CheckNationalIdPage />} />
              <Route path="/complete-student-info" element={<CompleteStudentInfoPage />} />
              <Route path="/exam" element={<ExamPage />} />
              <Route path="/get-exam" element={<GetExamPage />} />
              <Route path="/exam-completed" element={<ExamCompletedPage />} />
              <Route path="/contact" element={<ContactPage />} />
              <Route path="/apply" element={<ApplyPage />} />
              <Route path="/student-registration" element={<StudentRegistrationPage />} />
              <Route path="/student-status" element={<StudentStatusPage />} />
              <Route path="/student-complete-data" element={<StudentCompleteDataPage />} />

              <Route path="/admin/login" element={<AdminLoginPage />} />
              <Route
                path="/reception-coordinator/login"
                element={<Navigate to="/admin/login" replace />}
              />
              <Route
                path="/admin/dashboard"
                element={
                  <ProtectedStaffRoute allowedRoles={[STAFF_ROLES.INTERVIEWER]}>
                    <AdminDashboardPage />
                  </ProtectedStaffRoute>
                }
              />
              <Route
                path="/board-admin/dashboard"
                element={
                  <ProtectedStaffRoute allowedRoles={[STAFF_ROLES.BOARD]}>
                    <BoardDashboardPage />
                  </ProtectedStaffRoute>
                }
              />
              <Route
                path="/super-admin/dashboard"
                element={
                  <ProtectedStaffRoute allowedRoles={[STAFF_ROLES.SUPER_ADMIN]}>
                    <SuperAdminDashboardPage />
                  </ProtectedStaffRoute>
                }
              />
              <Route
                path="/student-affair/search"
                element={
                  <ProtectedStaffRoute allowedRoles={[STAFF_ROLES.STUDENT_AFFAIR]}>
                    <StaffAdminSearchPage />
                  </ProtectedStaffRoute>
                }
              />
              <Route
                path="/student-affair/edit"
                element={
                  <ProtectedStaffRoute allowedRoles={[STAFF_ROLES.STUDENT_AFFAIR]}>
                    <StaffAdminEditPage />
                  </ProtectedStaffRoute>
                }
              />
              <Route
                path="/reception-coordinator/register-student"
                element={
                  <ProtectedStaffRoute allowedRoles={[STAFF_ROLES.RECEPTION_COORDINATOR]}>
                    <RegisterStudentPage />
                  </ProtectedStaffRoute>
                }
              />
              <Route
                path="/admin/excel-upload"
                element={
                  <ProtectedStaffRoute allowedRoles={[STAFF_ROLES.SUPER_ADMIN]}>
                    <ExcelUploadPage />
                  </ProtectedStaffRoute>
                }
              />
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </Suspense>

          <GlobalChatbot
            isOpen={isChatbotOpen}
            onOpen={() => setIsChatbotOpen(true)}
            onClose={() => setIsChatbotOpen(false)}
          />
        </div>
      </Router>
    </AuthProvider>
  );
}

export default App;
