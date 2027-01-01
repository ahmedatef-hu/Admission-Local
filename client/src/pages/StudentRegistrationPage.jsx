import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { studentAPI } from "../utils/api";
import Button from "../components/ui/Button";
import Input from "../components/ui/Input";
import Label from "../components/ui/Label";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/Card";
import { Alert, AlertDescription } from "../components/ui/Alert";
import Header from "../components/layout/Header";
import Footer from "../components/layout/Footer";

const StudentRegistrationPage = () => {
  const [nationalId, setNationalId] = useState("");
  const [studentCode, setStudentCode] = useState("");
  const [email, setEmail] = useState("");
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState("");
  const navigate = useNavigate();

  const handleLogin = async () => {
    setError("");

    if (nationalId.trim().length !== 14) {
      setError("National ID must be exactly 14 digits.");
      return;
    }
    if (!studentCode.trim()) {
      setError("Student Code is required.");
      return;
    }
    if (!email.trim()) {
      setError("Unified Ministry Email is required.");
      return;
    }

    setIsLoading(true);
    try {
      const response = await studentAPI.studentLogin(nationalId, studentCode.trim(), email.trim());
      
      console.log("Login Response:", response.data);
      console.log("isFirstTime:", response.data.isFirstTime);
      console.log("hasCompletedData:", response.data.hasCompletedData);
      
      // Persist registration identifiers for complete-student-info
      sessionStorage.setItem("studentNationalId", nationalId.trim());
      sessionStorage.setItem("studentCode", studentCode.trim());
      sessionStorage.setItem("studentEmail", email.trim());

      // Check response for routing decision
      if (response.data.isFirstTime || !response.data.hasCompletedData) {
        // First time or hasn't completed data yet
        navigate("/complete-student-info");
      } else {
        // Returning student who completed data
        navigate("/student-status");
      }
    } catch (err) {
      if (err.response?.status === 401) {
        setError("Invalid credentials. Please check your information and try again.");
      } else if (err.response?.status === 400) {
        setError(
          err.response?.data?.message ||
            "Please check that all fields are valid and try again."
        );
      } else if (err.response?.status === 503) {
        setError(
          err.response?.data?.message ||
            "Unable to connect to the database. Please check the database connection and try again."
        );
      } else if (err.response?.status === 429) {
        const retryAfter = Number(err.response.headers?.["retry-after"]);
        setError(
          retryAfter > 0
            ? `Too many login attempts. Please try again in ${retryAfter} seconds.`
            : err.response?.data?.message ||
                "Too many login attempts. Please wait before trying again."
        );
      } else {
        setError(err.response?.data?.message || "Unable to verify your information right now. Please try again.");
      }
    } finally {
      setIsLoading(false);
    }
  };

  return (
    <div className="min-h-screen bg-gray-50">
      <Header />

      <div className="py-12">
        <div className="max-w-md mx-auto px-4">
          <Link
            to="/"
            className="inline-flex items-center text-[#ef3131] hover:underline mb-8 font-medium"
          >
            <svg
              className="h-4 w-4 mr-2"
              fill="none"
              stroke="currentColor"
              viewBox="0 0 24 24"
            >
              <path
                strokeLinecap="round"
                strokeLinejoin="round"
                strokeWidth={2}
                d="M15 19l-7-7 7-7"
              />
            </svg>
            Back to Home
          </Link>

          <Card className="border-0 shadow-lg">
            <CardHeader className="text-center pb-2">
              <div className="w-16 h-16 bg-[#ef3131]/10 rounded-2xl flex items-center justify-center mx-auto mb-4">
                <svg
                  className="h-8 w-8 text-[#ef3131]"
                  fill="none"
                  stroke="currentColor"
                  viewBox="0 0 24 24"
                >
                  <path
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    strokeWidth={2}
                    d="M16 7a4 4 0 11-8 0 4 4 0 018 0zM12 14a7 7 0 00-7 7h14a7 7 0 00-7-7z"
                  />
                </svg>
              </div>
              <CardTitle className="text-2xl font-bold text-gray-900">
                Student Login
              </CardTitle>
              <p className="text-gray-500 font-light text-sm mt-1">
                Enter your credentials to access your admission status.
              </p>
            </CardHeader>

            <CardContent className="space-y-5 pt-4">
              <div>
                <Label htmlFor="nationalId" className="text-sm font-medium text-gray-700">
                  National ID
                </Label>
                <Input
                  id="nationalId"
                  value={nationalId}
                  onChange={(e) =>
                    setNationalId(e.target.value.replace(/\D/g, "").slice(0, 14))
                  }
                  required
                  hideErrorMessage
                  placeholder="Enter your 14-digit National ID"
                  className="mt-1 h-11"
                  maxLength={14}
                  validation={{ nationalId: true }}
                  showValidation={true}
                />
                <p className="text-xs text-gray-400 mt-1">{nationalId.length}/14 digits</p>
              </div>

              <div>
                <Label htmlFor="studentCode" className="text-sm font-medium text-gray-700">
                  Student Code
                </Label>
                <Input
                  id="studentCode"
                  value={studentCode}
                  onChange={(e) => setStudentCode(e.target.value)}
                  required
                  hideErrorMessage
                  placeholder="Enter your Student Code"
                  className="mt-1 h-11"
                />
              </div>

              <div>
                <Label htmlFor="email" className="text-sm font-medium text-gray-700">
                  Unified Ministry Email
                </Label>
                <Input
                  id="email"
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  required
                  hideErrorMessage
                  placeholder="Enter your Unified Ministry Email"
                  className="mt-1 h-11"
                />
              </div>

              {error && (
                <Alert className="border-red-200 bg-red-50">
                  <AlertDescription className="text-red-700 text-sm font-medium">
                    {error}
                  </AlertDescription>
                </Alert>
              )}

              <Button
                onClick={handleLogin}
                className="w-full bg-[#ef3131] hover:bg-red-600 h-12 text-base font-semibold rounded-full"
                disabled={isLoading}
              >
                {isLoading ? (
                  <div className="flex items-center justify-center">
                    <div className="animate-spin rounded-full h-5 w-5 border-b-2 border-white mr-2" />
                    Verifying...
                  </div>
                ) : (
                  "Login"
                )}
              </Button>
            </CardContent>
          </Card>
        </div>
      </div>

      <Footer />
    </div>
  );
};

export default StudentRegistrationPage;
