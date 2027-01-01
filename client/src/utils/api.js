import axios from "axios";
import { currentConfig, debugError } from "./config.js";
import { getStoredStaffToken } from "./staffAuth.js";

// Create axios instance with environment-aware configuration
const api = axios.create({
  baseURL: currentConfig.apiBaseUrl,
  timeout: currentConfig.timeout,
  withCredentials: false,
  headers: {
    "Content-Type": "application/json",
  },
});

// Request interceptor to add auth tokens
api.interceptors.request.use(
  (config) => {
    // Don't add auth headers for student validation and exam submission endpoints
    if (
      config.url &&
      (config.url.includes("/Student/validate/") ||
        config.url.includes("/Student/validate-exam/") ||
        config.url.includes("/Student/submit-exam"))
    ) {
      return config;
    }

    const studentToken = sessionStorage.getItem("studentToken");

    const isStudentRequest = config.url?.includes("/Student/");
    if (isStudentRequest) {
      if (studentToken) {
        config.headers.Authorization = `Bearer ${studentToken}`;
      }
      return config;
    }

    // For staff requests: attach stored JWT if present and no header already set
    if (!config.headers.Authorization) {
      const staffToken = getStoredStaffToken();
      if (staffToken) {
        config.headers.Authorization = `Bearer ${staffToken}`;
      }
    }

    return config;
  },
  (error) => {
    debugError("API Request Error:", error);
    return Promise.reject(error);
  }
);

// Response interceptor for error handling
api.interceptors.response.use(
  (response) => response,
  (error) => {
    debugError("API Response Error:", error);

    if (error.response?.status === 401 && !error.config?.skipAuthRedirect) {
      const isStudentRequest = error.config?.url?.includes("/Student/");
      if (isStudentRequest) {
        sessionStorage.removeItem("studentToken");
        sessionStorage.removeItem("studentNationalId");
        sessionStorage.removeItem("examStudentData");
        window.location.replace("/verify-student");
      } else {
        window.location.replace("/admin/login");
      }
    }

    return Promise.reject(error);
  }
);

export const authAPI = {
  staffLogin: (credentials) =>
    api.post("/Auth/login", credentials),
  getSession: (token) =>
    api.get("/Auth/session", {
      skipAuthRedirect: true,
      headers: token ? { Authorization: `Bearer ${token}` } : undefined,
    }),
  logout: () =>
    api.post("/Auth/logout", null, { skipAuthRedirect: true }),
};


// Auth API
// export const authAPI = {
//   receptionCoordinatorLogin: (credentials) => api.post("/Auth/reception-coordinator/login", credentials),
//   adminLogin: (credentials) => api.post("/Auth/admin/login", credentials),
// };

// Reception Coordinator API
export const receptionCoordinatorAPI = {
  registerStudent: (studentData) =>
    api.post("/reception-coordinator/register-student", studentData),

  getStudents: () => api.get("/reception-coordinator/students"),
  resetApplicantAccessCode: (nationalId) =>
    api.post(`/reception-coordinator/student/${nationalId}/reset-access-code`),
};

// Student API
export const studentAPI = {
  startSession: (nationalId, accessCode, studentCode) =>
    api.post("/Student/session", { nationalId, accessCode, studentCode }, { skipAuthRedirect: true }),
  endSession: () => api.post("/Student/logout", null, { skipAuthRedirect: true }),
  studentLogin: (nationalId, studentCode, email) =>
    api.post("/Student/login", { nationalId, studentCode, email }, { skipAuthRedirect: true }),
  completeStudentData: (data) =>
    api.post("/Student/complete-data", data, { skipAuthRedirect: true }),
  validateNationalId: (nationalId) =>
    api.get(`/Student/validate/${nationalId}`),
  validateForExam: (nationalId) =>
    api.get(`/Student/validate-exam/${nationalId}`),
  getPortal: (nationalId) =>
    api.get(`/Student/portal/${nationalId}`),
  completeInfo: (studentInfo) =>
    api.post("/Student/complete-info", studentInfo),
  uploadDocument: (file, nationalId, documentType) => {
    const formData = new FormData();
    formData.append("file", file);
    return api.post(
      `/Student/upload-document?nationalId=${nationalId}&documentType=${documentType}`,
      formData,
      {
        headers: {
          "Content-Type": "multipart/form-data",
        },
      }
    );
  },
};

// Admin API
export const adminAPI = {
  getAllStudents: () => api.get("/Admin/students"),

  getStudentsPaginated: (params) =>
    api.get("/Admin/students/paginated", { params }),

  filterStudents: (filters) =>
    api.get("/Admin/students/filter", { params: filters }),

  setInterviewScore: (studentId, scoreOrPayload, interviewLab = 1, breakdown = {}) => {
    let payload;
    if (typeof scoreOrPayload === "object" && scoreOrPayload !== null) {
      payload = scoreOrPayload;
    } else {
      payload = {
        score: scoreOrPayload,
        interviewLab,
        presentationSkills: breakdown.presentationSkills ?? breakdown.presentation,
        technicalSoftwareSkills: breakdown.technicalSoftwareSkills ?? breakdown.technical,
        problemSolvingLogicalThinking: breakdown.problemSolvingLogicalThinking ?? breakdown.problemSolving,
        communicationTeamwork: breakdown.communicationTeamwork ?? breakdown.communication,
      };
    }
    return api.post(`/Admin/student/${studentId}/my-interview-score`, payload);
  },

  updateStudentStatus: (studentId, status) =>
    api.put(`/Admin/student/${studentId}/status`, { Status: status }),

  bulkUpdateStudentStatus: (studentIds, status) =>
    api.put("/Admin/students/status/bulk", { studentIds, status }),

  exportStudentsToExcel: (columns, exportOptions = {}) =>
    api.post(
      "/Admin/export-students-excel",
      { columns, ...exportOptions },
      { responseType: "blob" }
    ),

  getExportColumns: () => api.get("/Admin/export-students-columns"),

  getAdmissionSettings: () => api.get("/admin/settings"),

  saveAdmissionSettings: (settings) => api.post("/admin/settings", settings),

  getStudentReportPdf: (studentId) =>
    api.get(`/superadmin/students/${studentId}/report`, {
      responseType: "blob",
    }),
};

// Student Affair API
export const studentAffairAPI = {
  searchStudent: (nationalId) =>
    api.get(`/student-affair/search-student/${nationalId}`),
  searchByStudentCode: (studentCode) =>
    api.get(`/student-affair/search-by-student-code/${encodeURIComponent(studentCode)}`),
  searchByName: (query) =>
    api.get("/student-affair/search-by-name", { params: { query } }),
  updateStudent: (nationalId, updateData) =>
    api.put(`/student-affair/update-student/${nationalId}`, updateData),
};

// Exam API
export const examAPI = {
  getQuestionsTemplate: () => api.get("/Exam/questions-template", { responseType: "blob" }),
  importQuestions: (formData) =>
    api.post("/Exam/import-questions", formData, {
      headers: {
        "Content-Type": "multipart/form-data",
      },
    }),

  getSections: () => api.get("/Exam/sections"),
  getSectionsWithSchoolType: (nationalId) =>
    api.get(`/Exam/sections/${nationalId}`),
  getQuestionsBySection: (sectionName) =>
    api.get(`/Exam/questions/${sectionName}`),
  getQuestionsBySectionWithSchoolType: (sectionName, nationalId) =>
    api.get(`/Exam/questions/${sectionName}/${nationalId}`),
  getExamTiming: (nationalId) => api.get(`/Exam/timing/${nationalId}`),
  getExamResults: (nationalId) => api.get(`/Exam/results/${nationalId}`),
  getStudentAnswers: (nationalId) => api.get(`/Exam/answers/${nationalId}`),
  getAllResults: () => api.get("/Exam/all-results"),
  requestTimeExtension: (data) => api.post("/Exam/request-extension", {
    NationalId: data.nationalId,
    CoordinatorEmail: data.coordinatorEmail,
    CoordinatorPassword: data.coordinatorPassword,
    ExtensionMinutes: data.extensionMinutes
  }),
  submitAnswers: (data) => api.post("/Exam/submit-answers", data),
};

export default api;
