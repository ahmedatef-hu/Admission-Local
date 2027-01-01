"use client";

import { useState } from "react";
import { useNavigate, Link } from "react-router-dom";
import Button from "../components/ui/Button";
import Input from "../components/ui/Input";
import Label from "../components/ui/Label";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/Card";
import { Alert, AlertDescription } from "../components/ui/Alert";
import Header from "../components/layout/Header";
import Footer from "../components/layout/Footer";
import { studentAPI } from "../utils/api";

const VerifyStudentPage = () => {
  const [searchMode, setSearchMode] = useState("nationalId");
  const [nationalId, setNationalId] = useState("");
  const [studentCode, setStudentCode] = useState("");
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState("");
  const navigate = useNavigate();

  const handleSubmit = async () => {
    if (searchMode === "nationalId" && nationalId.length !== 14) {
      setError("National ID must be 14 digits");
      return;
    }
    if (searchMode === "studentCode" && !studentCode.trim()) {
      setError("Please enter your Student Code");
      return;
    }

    setIsLoading(true);
    setError("");

    try {
      const sessionResponse = await studentAPI.startSession(
        searchMode === "nationalId" ? nationalId : "",
        "",
        searchMode === "studentCode" ? studentCode.trim().toUpperCase() : undefined
      );
      const resolvedNationalId =
        sessionResponse.data?.NationalId || sessionResponse.data?.nationalId || nationalId;

      const response = await studentAPI.validateForExam(resolvedNationalId);

      if (response.data.examCompleted) {
        setError("لقد أكملت الامتحان من قبل. لا يمكنك إعادة الامتحان مرة أخرى.");
        return;
      }

      sessionStorage.setItem("studentNationalId", resolvedNationalId);
      sessionStorage.setItem("examToken", "verified");
      navigate("/get-exam");
    } catch (err) {
      if (err.response?.status === 404) {
        setError("لم يتم العثور على بياناتك. يرجى التواصل مع الاستقبال.");
      } else if (err.response?.status === 400) {
        const errorData = err.response?.data;
        setError(errorData?.message || errorData || "Failed to verify student. Please try again.");
      } else {
        setError(err.response?.data || "Failed to verify student. Please try again.");
      }
    } finally {
      setIsLoading(false);
    }
  };

  const isDisabled =
    isLoading ||
    (searchMode === "nationalId" ? nationalId.length !== 14 : !studentCode.trim());

  return (
    <div className="min-h-screen bg-gray-50">
      <Header />
      <div className="py-12">
        <div className="max-w-md mx-auto px-4">
          <Link
            to="/apply-options"
            className="inline-flex items-center text-[#ef3131] hover:underline mb-8 font-medium"
          >
            <svg className="h-4 w-4 mr-2" fill="none" stroke="currentColor" viewBox="0 0 24 24">
              <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M15 19l-7-7 7-7" />
            </svg>
            Back to Application Options
          </Link>

          <Card className="border-0 smooth-shadow">
            <CardHeader className="text-center">
              <div className="w-16 h-16 bg-[#ef3131]/10 rounded-2xl flex items-center justify-center mx-auto mb-4">
                <svg className="h-8 w-8 text-[#ef3131]" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2}
                    d="M20.618 5.984A11.955 11.955 0 0112 2.944a11.955 11.955 0 01-8.618 3.04A12.02 12.02 0 003 9c0 5.591 3.824 10.29 9 11.622 5.176-1.332 9-6.03 9-11.622 0-1.042-.133-2.052-.382-3.016zM12 9v2m0 4h.01" />
                </svg>
              </div>
              <CardTitle className="text-2xl font-bold text-gray-900">Student Verification</CardTitle>
              <p className="text-gray-600 font-light">
                Enter your National ID or Student Code to access your exam
              </p>
            </CardHeader>

            <CardContent className="space-y-6">
              {/* Toggle */}
              <div className="flex rounded-lg bg-gray-100 p-1">
                <button
                  type="button"
                  onClick={() => { setSearchMode("nationalId"); setError(""); }}
                  className={`flex-1 py-2 text-xs font-semibold rounded-md transition-all ${
                    searchMode === "nationalId"
                      ? "bg-white text-[#ef3131] shadow-sm"
                      : "text-gray-600 hover:text-gray-900"
                  }`}
                >
                  National ID
                </button>
                <button
                  type="button"
                  onClick={() => { setSearchMode("studentCode"); setError(""); }}
                  className={`flex-1 py-2 text-xs font-semibold rounded-md transition-all ${
                    searchMode === "studentCode"
                      ? "bg-white text-[#ef3131] shadow-sm"
                      : "text-gray-600 hover:text-gray-900"
                  }`}
                >
                  Student Code
                </button>
              </div>

              {searchMode === "nationalId" ? (
                <div>
                  <Label htmlFor="nationalId" className="text-base font-medium">National ID</Label>
                  <Input
                    id="nationalId"
                    value={nationalId}
                    onChange={(e) => setNationalId(e.target.value.replace(/\D/g, "").slice(0, 14))}
                    placeholder="Enter your 14-digit National ID"
                    className="mt-2 h-12 text-lg"
                    maxLength={14}
                    validation={{ nationalId: true }}
                    showValidation={true}
                  />
                  <p className="text-sm text-gray-500 mt-2">{nationalId.length}/14 digits</p>
                </div>
              ) : (
                <div>
                  <Label htmlFor="studentCode" className="text-base font-medium">Student Code</Label>
                  <Input
                    id="studentCode"
                    value={studentCode}
                    onChange={(e) => setStudentCode(e.target.value.trim().toUpperCase().slice(0, 6))}
                    placeholder="Enter your Student Code"
                    className="mt-2 h-12 text-lg font-mono"
                    maxLength={6}
                  />
                </div>
              )}

              {error && (
                <Alert className="border-red-200 bg-red-50">
                  <AlertDescription className="text-red-700 font-medium">{error}</AlertDescription>
                </Alert>
              )}

              <Button
                onClick={handleSubmit}
                className="w-full bg-[#ef3131] hover:bg-red-600 h-12 text-lg font-semibold rounded-full"
                disabled={isDisabled}
              >
                {isLoading ? (
                  <div className="flex items-center justify-center">
                    <div className="animate-spin rounded-full h-5 w-5 border-b-2 border-white mr-2" />
                    Verifying...
                  </div>
                ) : (
                  "Verify & Continue"
                )}
              </Button>

              <div className="text-center pt-4 border-t">
                <p className="text-gray-600 text-sm mb-4">Don't have your information registered yet?</p>
                <Link to="/apply-options">
                  <Button variant="outline" className="border-[#ef3131] text-[#ef3131] hover:bg-[#ef3131] hover:text-white bg-transparent">
                    Visit Our School to Enroll
                  </Button>
                </Link>
              </div>
            </CardContent>
          </Card>
        </div>
      </div>
      <Footer />
    </div>
  );
};

export default VerifyStudentPage;
