"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import Button from "../components/ui/Button";
import Input from "../components/ui/Input";
import Label from "../components/ui/Label";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/Card";
import Checkbox from "../components/ui/Checkbox";
import Header from "../components/layout/Header";
import Footer from "../components/layout/Footer";
import { receptionCoordinatorAPI } from "../utils/api";
import { useAuth } from "../context/AuthContext";
import {
  calculateAgeYears,
  evaluateNationalIdDob,
} from "../utils/nationalIdDob";

const DRAFT_KEY = "receptionCoordinatorRegisterDraft";

const initialFormData = {
  studentNameAr: "",
  nationalId: "",
  mathScore: "",
  englishScore: "",
  finalYearScore: "",
  ministryExamPercentage: "",
  studentCode: "",
  unifiedMinistryEmail: "",
};

const AZHAR_MAX_SCORE = 490;
const REGULAR_MAX_SCORE = 280;

const RegisterStudentPage = () => {
  const [formData, setFormData] = useState(initialFormData);
  const [isAcceptanceLetterReceived, setIsAcceptanceLetterReceived] = useState(false);
  const [isAzharStudent, setIsAzharStudent] = useState(false);
  const [azharRawScore, setAzharRawScore] = useState("");
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");
  const [students, setStudents] = useState([]);
  const [isStudentsModalOpen, setIsStudentsModalOpen] = useState(false);
  const [searchQuery, setSearchQuery] = useState("");
  const [isLoadingStudents, setIsLoadingStudents] = useState(false);
  const [formKey, setFormKey] = useState(0);
  const formRef = useRef(null);
  const navigate = useNavigate();

const { adminToken, logoutAdmin } = useAuth();

const handleLogout = () => {
  logoutAdmin();
  navigate("/", { replace: true });
};

  const nationalIdInsights = useMemo(
    () => evaluateNationalIdDob(formData.nationalId),
    [formData.nationalId]
  );

  const calculatedAge = useMemo(
    () => calculateAgeYears(nationalIdInsights.inferredDateString),
    [nationalIdInsights.inferredDateString]
  );

  const completionPercent = useMemo(() => {
    const requiredFields = [
      formData.studentNameAr,
      formData.nationalId,
      nationalIdInsights.inferredDateString,
      formData.mathScore,
      formData.englishScore,
      formData.finalYearScore,
      formData.studentCode,
      formData.unifiedMinistryEmail,
    ];

    if (isAcceptanceLetterReceived) {
      requiredFields.push(formData.ministryExamPercentage);
    }

    const completed = requiredFields.filter(
      (value) => String(value ?? "").trim() !== ""
    ).length;

    return Math.round((completed / requiredFields.length) * 100);
  }, [formData, isAcceptanceLetterReceived, nationalIdInsights.inferredDateString]);

  const ageStatus = useMemo(() => {
    if (!nationalIdInsights.isComplete) return "Pending";
    if (!nationalIdInsights.isDatePartValid) return "Invalid DOB in National ID";
    if (nationalIdInsights.isValid) return "Within age policy";
    return "Needs DOB review";
  }, [nationalIdInsights]);

  const filteredStudents = useMemo(() => {
    const query = searchQuery.trim().toLowerCase();
    if (!query) return students;

    return students.filter((student) => {
      const fullName = (student.fullName || "").toString().toLowerCase();
      const nationalId = (student.nationalId || "").toString();
      return fullName.includes(query) || nationalId.includes(query);
    });
  }, [students, searchQuery]);

  const duplicateStudent = useMemo(() => {
    if (!/^\d{14}$/.test(formData.nationalId)) return null;
    return students.find((student) => student.nationalId === formData.nationalId) || null;
  }, [students, formData.nationalId]);

  const validationRadar = useMemo(() => {
    const inRange = (value, min, max) => {
      const parsed = parseFloat(value);
      return Number.isFinite(parsed) && parsed >= min && parsed <= max;
    };

    return [
      {
        label: "National ID format",
        status: /^\d{14}$/.test(formData.nationalId) ? "ok" : "review",
      },
      {
        label: "DOB admission policy",
        status: nationalIdInsights.status,
      },
      {
        label: "Math score range (0-60)",
        status: inRange(formData.mathScore, 0, 60) ? "ok" : "review",
      },
      {
        label: "English score range (0-60)",
        status: inRange(formData.englishScore, 0, 60) ? "ok" : "review",
      },
      {
        label: isAzharStudent ? "Azhar score range (0-490)" : "Final Prep score range (0-280)",
        status: (
          isAzharStudent
            ? inRange(azharRawScore, 0, 490)
            : inRange(formData.finalYearScore, 0, 280)
        )
          ? "ok"
          : "review",
      },
      {
        label: "Ministry percentage (when required)",
        status: (
          !isAcceptanceLetterReceived ||
          inRange(formData.ministryExamPercentage, 0, 100)
        )
          ? "ok"
          : "review",
      },
    ];
  }, [
    formData.nationalId,
    nationalIdInsights.status,
    formData.mathScore,
    formData.englishScore,
    formData.finalYearScore,
    formData.ministryExamPercentage,
    isAcceptanceLetterReceived,
    isAzharStudent,
    azharRawScore,
  ]);

  useEffect(() => {
    if (!adminToken) {
        navigate("/admin/login", { replace: true });
      return;
    }

    const savedDraft = sessionStorage.getItem(DRAFT_KEY);
    if (!savedDraft) return;

    try {
      const parsed = JSON.parse(savedDraft);
      if (parsed?.formData) {
        setFormData((prev) => ({
          ...prev,
          studentNameAr: parsed.formData.studentNameAr ?? prev.studentNameAr,
          nationalId: parsed.formData.nationalId ?? prev.nationalId,
          mathScore: parsed.formData.mathScore ?? prev.mathScore,
          englishScore: parsed.formData.englishScore ?? prev.englishScore,
          finalYearScore: parsed.formData.finalYearScore ?? prev.finalYearScore,
          ministryExamPercentage:
            parsed.formData.ministryExamPercentage ?? prev.ministryExamPercentage,
          studentCode: parsed.formData.studentCode ?? prev.studentCode,
          unifiedMinistryEmail: parsed.formData.unifiedMinistryEmail ?? prev.unifiedMinistryEmail,
        }));
      }
      if (typeof parsed?.isAcceptanceLetterReceived === "boolean") {
        setIsAcceptanceLetterReceived(parsed.isAcceptanceLetterReceived);
      }
      if (typeof parsed?.isAzharStudent === "boolean") {
        setIsAzharStudent(parsed.isAzharStudent);
      }
      if (parsed?.azharRawScore !== undefined) {
        setAzharRawScore(parsed.azharRawScore);
      }
    } catch {
      sessionStorage.removeItem(DRAFT_KEY);
    }
  }, [adminToken, navigate]);

  useEffect(() => {
    const hasAnyValue =
      Object.values(formData).some((value) => String(value ?? "").trim() !== "") ||
      isAcceptanceLetterReceived ||
      isAzharStudent;

    if (!hasAnyValue) {
      sessionStorage.removeItem(DRAFT_KEY);
      return;
    }

    sessionStorage.setItem(
      DRAFT_KEY,
      JSON.stringify({
        formData,
        isAcceptanceLetterReceived,
        isAzharStudent,
        azharRawScore,
      })
    );
  }, [formData, isAcceptanceLetterReceived, isAzharStudent, azharRawScore]);

  const loadStudents = useCallback(async () => {
    try {
      setIsLoadingStudents(true);
      const response = await receptionCoordinatorAPI.getStudents();
      setStudents(response.data);
    } catch {
      setError("Failed to load students");
    } finally {
      setIsLoadingStudents(false);
    }
  }, []);

  useEffect(() => {
    if (adminToken && students.length === 0) {
      loadStudents();
    }
  }, [adminToken, loadStudents, students.length]);

  useEffect(() => {
    const onKeyDown = async (event) => {
      if (event.ctrlKey && event.key === "Enter") {
        event.preventDefault();
        formRef.current?.requestSubmit();
        return;
      }

      if (event.altKey && event.key.toLowerCase() === "n") {
        event.preventDefault();
        document.getElementById("nationalId")?.focus();
        return;
      }

      if (event.altKey && event.key.toLowerCase() === "r") {
        event.preventDefault();
        setIsStudentsModalOpen(true);
        await loadStudents();
      }
    };

    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [loadStudents]);

  const handleInputChange = (field, value) => {
    let processedValue = value;

    const maxLengths = {
      studentNameAr: 100,
    };

    if (maxLengths[field] && value.length > maxLengths[field]) {
      processedValue = value.slice(0, maxLengths[field]);
    }

    const numericConstraints = {
      mathScore: { min: 0, max: 60 },
      englishScore: { min: 0, max: 60 },
      finalYearScore: { min: 0, max: 280 },
      ministryExamPercentage: { min: 0, max: 100 },
    };

    if (numericConstraints[field]) {
      const numericValue = parseFloat(value);
      if (!isNaN(numericValue)) {
        if (numericValue < numericConstraints[field].min) {
          processedValue = numericConstraints[field].min.toString();
        } else if (numericValue > numericConstraints[field].max) {
          processedValue = numericConstraints[field].max.toString();
        }
      }
    }

    setFormData((prev) => ({ ...prev, [field]: processedValue }));

    if (error) setError("");
    if (success) setSuccess("");
  };

  const handleDecimalScoreChange = (field, value, max) => {
    if (
      value === "" ||
      value === "." ||
      value.endsWith(".") ||
      /^\d*\.?\d*$/.test(value)
    ) {
      const numValue = parseFloat(value);
      if (!isNaN(numValue) && numValue > max) {
        handleInputChange(field, String(max));
      } else {
        handleInputChange(field, value);
      }
    }
  };

  const handleAzharScoreChange = (value) => {
    // Allow only valid numeric input up to 490
    if (
      value === "" ||
      value === "." ||
      value.endsWith(".") ||
      /^\d*\.?\d*$/.test(value)
    ) {
      const numValue = parseFloat(value);
      if (!isNaN(numValue) && numValue > AZHAR_MAX_SCORE) {
        setAzharRawScore(String(AZHAR_MAX_SCORE));
        const converted = String(REGULAR_MAX_SCORE); // 490/490 * 280 = 280
        setFormData((prev) => ({ ...prev, finalYearScore: converted }));
      } else {
        setAzharRawScore(value);
        if (!isNaN(numValue) && numValue >= 0) {
          // Round to 2 decimal places, capped at 280
          const raw = (numValue * REGULAR_MAX_SCORE) / AZHAR_MAX_SCORE;
          const converted = String(Math.min(parseFloat(raw.toFixed(2)), REGULAR_MAX_SCORE));
          setFormData((prev) => ({ ...prev, finalYearScore: converted }));
        } else {
          setFormData((prev) => ({ ...prev, finalYearScore: "" }));
        }
      }
    }
  };

  const handleAzharToggle = (isAzhar) => {
    setIsAzharStudent(isAzhar);
    setAzharRawScore("");
    setFormData((prev) => ({ ...prev, finalYearScore: "" }));
  };

  const validateForm = () => {
    const errors = [];

    if (!formData.studentNameAr) errors.push("Arabic student name is required");
    if (!formData.nationalId) {
      errors.push("National ID is required");
    } else if (!/^\d{14}$/.test(formData.nationalId)) {
      errors.push("National ID must be 14 digits");
    } else if (!nationalIdInsights.isValid || !nationalIdInsights.inferredDateString) {
      errors.push(
        nationalIdInsights.error || "National ID does not contain a valid Date of Birth"
      );
    }
    if (!formData.studentCode || !formData.studentCode.trim()) errors.push("Student Code is required");

    if (!formData.unifiedMinistryEmail || !formData.unifiedMinistryEmail.trim()) {
      errors.push("Unified Ministry Email is required");
    } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(formData.unifiedMinistryEmail.trim())) {
      errors.push("Please enter a valid email address");
    }

    if (formData.studentNameAr && formData.studentNameAr.length > 100) {
      errors.push("Arabic student name must be less than 100 characters");
    }

    if (
      isAcceptanceLetterReceived &&
      (!formData.ministryExamPercentage || formData.ministryExamPercentage === "")
    ) {
      errors.push("Please enter the Ministry Exam percentage");
    }

    if (isAcceptanceLetterReceived) {
      const percentage = parseFloat(formData.ministryExamPercentage);
      if (isNaN(percentage) || percentage < 0 || percentage > 100) {
        errors.push("Ministry Exam percentage must be between 0 and 100");
      }
    }

    const mathScore = parseFloat(formData.mathScore);
    const englishScore = parseFloat(formData.englishScore);
    const finalYearScore = parseFloat(formData.finalYearScore);

    if (isNaN(mathScore) || mathScore < 0 || mathScore > 60) {
      errors.push("Math score must be between 0 and 60");
    }

    if (isNaN(englishScore) || englishScore < 0 || englishScore > 60) {
      errors.push("English score must be between 0 and 60");
    }

    if (isAzharStudent) {
      const azharScore = parseFloat(azharRawScore);
      if (isNaN(azharScore) || azharScore < 0 || azharScore > 490) {
        errors.push("Azhar score must be between 0 and 490");
      }
    } else {
      if (isNaN(finalYearScore) || finalYearScore < 0 || finalYearScore > 280) {
        errors.push("Final Prep score must be between 0 and 280");
      }
    }

    return errors;
  };

  const resetForm = (clearMessages = true) => {
    setFormData(initialFormData);
    setIsAcceptanceLetterReceived(false);
    setIsAzharStudent(false);
    setAzharRawScore("");
    if (clearMessages) {
      setError("");
      setSuccess("");
    }
    setFormKey((prev) => prev + 1);
    sessionStorage.removeItem(DRAFT_KEY);
  };

  const handleSubmit = async (e) => {
    e.preventDefault();

    setIsLoading(true);
    setError("");
    setSuccess("");

    const errors = validateForm();
    if (errors.length > 0) {
      setError(errors.join("\n"));
      setIsLoading(false);
      window.scrollTo({ top: 0, behavior: "smooth" });
      return;
    }

    window.scrollTo({ top: 0, behavior: "smooth" });

    try {
      const studentData = {
        studentNameAr: formData.studentNameAr,
        nationalId: formData.nationalId,
        mathScore: parseFloat(formData.mathScore),
        englishScore: parseFloat(formData.englishScore),
        finalYearScore: parseFloat(formData.finalYearScore),
        isAcceptanceLetterReceived: formData.ministryExamPercentage !== "" && formData.ministryExamPercentage !== null,
        ministryExamPercentage: formData.ministryExamPercentage !== "" && formData.ministryExamPercentage !== null
          ? parseFloat(formData.ministryExamPercentage)
          : 0,
        dateOfBirth: nationalIdInsights.inferredDateString,
        studentCode: formData.studentCode.trim(),
        unifiedMinistryEmail: formData.unifiedMinistryEmail.trim(),
      };

      const response = await receptionCoordinatorAPI.registerStudent(studentData);

      setSuccess(
        `Student registered successfully. Application access code: ${response.data?.data?.applicationAccessCode}. ` +
        "Give this code to the applicant now; it will not be shown again."
      );
      window.scrollTo({ top: 0, behavior: "smooth" });

      await loadStudents();
      resetForm(false);
      setError("");
    } catch (err) {
      const errorData = err.response?.data;
      let errorMessage = "Failed to register student. Please try again.";

      if (typeof errorData === "string") {
        errorMessage = errorData;
      } else if (errorData?.errors) {
        errorMessage = Object.values(errorData.errors).flat().join('\n');
      } else if (errorData?.title) {
        errorMessage = errorData.title;
      } else if (errorData?.message) {
        errorMessage = errorData.message;
      } else if (errorData) {
        errorMessage = JSON.stringify(errorData);
      }

      setError(errorMessage);
    } finally {
      setIsLoading(false);
    }
  };

  const resetApplicantAccessCode = async (nationalId) => {
    try {
      const response = await receptionCoordinatorAPI.resetApplicantAccessCode(nationalId);
      setSuccess(
        `New application access code for ${nationalId}: ${response.data?.applicationAccessCode}. ` +
        "Give this code to the applicant now; it will not be shown again."
      );
      setIsStudentsModalOpen(false);
      window.scrollTo({ top: 0, behavior: "smooth" });
    } catch (err) {
      setError(err.response?.data?.message || err.response?.data || "Failed to reset the access code.");
    }
  };

  return (
    <div className="min-h-screen bg-[radial-gradient(circle_at_0%_0%,rgba(239,49,49,0.12),transparent_35%),radial-gradient(circle_at_100%_0%,rgba(239,49,49,0.08),transparent_30%),linear-gradient(to_bottom,#f8fafc,#f1f5f9)]">
      <Header />
<div className="flex justify-end px-4 pt-4 max-w-7xl mx-auto">
  <Button
    type="button"
    onClick={handleLogout}
    className="bg-red-600 text-white hover:bg-red-700 rounded-full px-6"
  >
    Logout
  </Button>
</div>

      <div className="py-8 md:py-12">
        <div className="max-w-7xl mx-auto px-4">
          <Link
            to="/apply-options"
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
            Back to Application Options
          </Link>

          <div className="grid grid-cols-1 xl:grid-cols-[1fr_320px] gap-6 items-start">
            <Card className="border-0 shadow-2xl bg-white overflow-hidden">
              <CardHeader className="bg-gradient-to-r from-[#ef3131] via-red-500 to-[#ef3131] text-white p-6 md:p-8">
                <div className="flex flex-col md:flex-row md:items-start md:justify-between gap-4">
                  <div className="flex items-start gap-4">
                    <div className="w-14 h-14 bg-white/20 rounded-2xl flex items-center justify-center flex-shrink-0">
                      <svg
                        className="h-7 w-7 text-white"
                        fill="none"
                        stroke="currentColor"
                        viewBox="0 0 24 24"
                      >
                        <path
                          strokeLinecap="round"
                          strokeLinejoin="round"
                          strokeWidth={2}
                          d="M12 4.354a4 4 0 110 5.292M15 21H3v-1a6 6 0 0112 0v1zm0 0h6v-1a6 6 0 00-9-5.197m13.5-9a2.5 2.5 0 11-5 0 2.5 2.5 0 015 0z"
                        />
                      </svg>
                    </div>
                    <div>
                      <CardTitle className="text-2xl md:text-3xl font-bold">
                        Register New Student
                      </CardTitle>
                      <p className="text-white/90 mt-1">
                        High-accuracy intake form for reception coordinators
                      </p>
                    </div>
                  </div>

                  <Button
                    type="button"
                    onClick={async () => {
                      setIsStudentsModalOpen(true);
                      await loadStudents();
                    }}
                    className="bg-slate-900 text-white hover:bg-black rounded-full px-5"
                  >
                    Registered Students ({students.length})
                  </Button>
                </div>

                <div className="mt-5">
                  <div className="flex items-center justify-between text-sm text-white/90 mb-2">
                    <span>Form completion</span>
                    <span>{completionPercent}%</span>
                  </div>
                  <div className="h-2 bg-white/25 rounded-full overflow-hidden">
                    <div
                      className="h-full bg-white rounded-full transition-all duration-300"
                      style={{ width: `${completionPercent}%` }}
                    />
                  </div>
                  <div className="mt-3 flex flex-wrap gap-2 text-xs text-white/90">
                    <span className="px-2 py-1 rounded-full bg-white/15 border border-white/20">
                      `Ctrl+Enter` submit
                    </span>
                    <span className="px-2 py-1 rounded-full bg-white/15 border border-white/20">
                      `Alt+N` focus National ID
                    </span>
                    <span className="px-2 py-1 rounded-full bg-white/15 border border-white/20">
                      `Alt+R` open students list
                    </span>
                  </div>
                </div>
              </CardHeader>

              <CardContent className="p-5 md:p-8">
                {error && (
                  <div className="mb-6 p-4 bg-red-50 border border-red-200 rounded-lg">
                    <p className="text-red-600 text-sm whitespace-pre-line">{error}</p>
                  </div>
                )}

                {success && (
                  <div className="mb-6 p-4 bg-green-50 border border-green-200 rounded-lg">
                    <p className="text-green-600 text-sm">{success}</p>
                  </div>
                )}

                <form ref={formRef} key={formKey} onSubmit={handleSubmit} className="space-y-7">
                  <section className="rounded-xl border border-gray-200 bg-gray-50/60 p-4 md:p-5">
                    <h3 className="text-lg font-semibold text-gray-900 mb-4">Student Identity</h3>
                    <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                      <div>
                        <Label htmlFor="studentNameAr" className="text-base font-medium text-gray-700">
                          Student Name In Arabic:
                        </Label>
                        <Input
                          key={`studentNameAr-${formKey}`}
                          id="studentNameAr"
                          value={formData.studentNameAr}
                          onChange={(e) => handleInputChange("studentNameAr", e.target.value)}
                          placeholder="Enter student's full name in Arabic"
                          className="mt-2 h-11 md:h-12 text-base bg-white"
                          validation={{ name: true }}
                          required
                          maxLength={100}
                        />
                      </div>

                      <div>
                        <Label htmlFor="nationalId" className="text-base font-medium text-gray-700">
                          National ID:
                        </Label>
                        <Input
                          key={`nationalId-${formKey}`}
                          id="nationalId"
                          value={formData.nationalId}
                          onChange={(e) =>
                            handleInputChange(
                              "nationalId",
                              e.target.value.replace(/\D/g, "").slice(0, 14)
                            )
                          }
                          placeholder="Enter National ID (e.g., 14 digits)"
                          className="mt-2 h-11 md:h-12 text-base bg-white"
                          maxLength={14}
                          validation={{ nationalId: true }}
                          required
                        />
                        <p className="text-sm text-gray-500 mt-1">{formData.nationalId.length}/14 digits</p>
                        {nationalIdInsights.isComplete && !nationalIdInsights.isValid && (
                          <p className="text-sm text-red-600 mt-1">{nationalIdInsights.error}</p>
                        )}
                        {duplicateStudent && (
                          <p className="text-sm text-amber-700 mt-1">
                            Warning: this National ID already exists for {duplicateStudent.fullName || "a student"}.
                          </p>
                        )}
                      </div>

                      {/* Student Code */}
                      <div>
                        <Label htmlFor="studentCode" className="text-base font-medium text-gray-700">
                          Student Code: <span className="text-red-500">*</span>
                        </Label>
                        <Input
                          key={`studentCode-${formKey}`}
                          id="studentCode"
                          value={formData.studentCode}
                          onChange={(e) =>
                            handleInputChange(
                              "studentCode",
                              e.target.value.replace(/\D/g, "").slice(0, 6)
                            )
                          }
                          placeholder="Enter 6-digit Student Code"
                          className="mt-2 h-11 md:h-12 text-base bg-white font-mono"
                          maxLength={6}
                          required
                        />
                      </div>

                      {/* Unified Ministry Email */}
                      <div className="md:col-span-2">
                        <Label htmlFor="unifiedMinistryEmail" className="text-base font-medium text-gray-700">
                          Unified Ministry Email: <span className="text-red-500">*</span>
                        </Label>
                        <Input
                          key={`unifiedMinistryEmail-${formKey}`}
                          id="unifiedMinistryEmail"
                          type="email"
                          value={formData.unifiedMinistryEmail}
                          onChange={(e) =>
                            handleInputChange("unifiedMinistryEmail", e.target.value.trim())
                          }
                          placeholder="Enter student's Unified Ministry Email"
                          className="mt-2 h-11 md:h-12 text-base bg-white"
                          required
                        />
                      </div>
                    </div>
                  </section>

                  <section className="rounded-xl border border-gray-200 bg-gray-50/60 p-4 md:p-5">
                    <h3 className="text-lg font-semibold text-gray-900 mb-4">Academic Scores</h3>
                    <div className="grid md:grid-cols-3 gap-4">
                      <div>
                        <Label htmlFor="mathScore" className="text-base font-medium text-gray-700">
                          Math Score:
                        </Label>
                        <Input
                          key={`mathScore-${formKey}`}
                          id="mathScore"
                          type="text"
                          min="0"
                          max="60"
                          value={formData.mathScore}
                          onChange={(e) => handleDecimalScoreChange("mathScore", e.target.value, 60)}
                          placeholder="Enter Math score (0-60)"
                          className="mt-2 h-11 md:h-12 text-base bg-white"
                          required
                        />
                        <p className="text-sm text-gray-500 mt-1">Allowed range: 0.0 to 60.0</p>
                      </div>

                      <div>
                        <Label htmlFor="englishScore" className="text-base font-medium text-gray-700">
                          English Score:
                        </Label>
                        <Input
                          key={`englishScore-${formKey}`}
                          id="englishScore"
                          type="text"
                          min="0"
                          max="60"
                          value={formData.englishScore}
                          onChange={(e) => handleDecimalScoreChange("englishScore", e.target.value, 60)}
                          placeholder="Enter English score (0-60)"
                          className="mt-2 h-11 md:h-12 text-base bg-white"
                          required
                        />
                        <p className="text-sm text-gray-500 mt-1">Allowed range: 0.0 to 60.0</p>
                      </div>

                      <div>
                        <div className="flex items-center justify-between flex-wrap gap-2">
                          <Label htmlFor="finalYearScore" className="text-base font-medium text-gray-700">
                            Final Prep Score:
                          </Label>
                          <div className="flex gap-3">
                            <label className="flex items-center gap-1.5 cursor-pointer">
                              <input
                                type="radio"
                                name="studentType"
                                value="government"
                                checked={!isAzharStudent}
                                onChange={() => handleAzharToggle(false)}
                                className="accent-[#ef3131] w-4 h-4"
                              />
                              <span className="text-sm font-medium text-gray-600">حكومي</span>
                            </label>
                            <label className="flex items-center gap-1.5 cursor-pointer">
                              <input
                                type="radio"
                                name="studentType"
                                value="azhar"
                                checked={isAzharStudent}
                                onChange={() => handleAzharToggle(true)}
                                className="accent-[#ef3131] w-4 h-4"
                              />
                              <span className="text-sm font-medium text-gray-600">أزهر</span>
                            </label>
                          </div>
                        </div>

                        {isAzharStudent ? (
                          <>
                            <Input
                              key={`azharRawScore-${formKey}`}
                              id="azharRawScore"
                              type="text"
                              value={azharRawScore}
                              onChange={(e) => handleAzharScoreChange(e.target.value)}
                              placeholder="Enter Final Prep score (0-490)"
                              className="mt-2 h-11 md:h-12 text-base bg-white"
                              required
                            />
                            <p className="text-sm text-gray-500 mt-1">Allowed range: 0.0 to 490.0</p>
                          </>
                        ) : (
                          <>
                            <Input
                              key={`finalYearScore-${formKey}`}
                              id="finalYearScore"
                              type="text"
                              min="0"
                              max="280"
                              value={formData.finalYearScore}
                              onChange={(e) => handleDecimalScoreChange("finalYearScore", e.target.value, 280)}
                              placeholder="Enter Final Prep score (0-280)"
                              className="mt-2 h-11 md:h-12 text-base bg-white"
                              required
                            />
                            <p className="text-sm text-gray-500 mt-1">Allowed range: 0.0 to 280.0</p>
                          </>
                        )}
                      </div>
                    </div>
                  </section>

                  <section className="rounded-xl border border-gray-200 bg-gray-50/60 p-4 md:p-5">
                    <h3 className="text-lg font-semibold text-gray-900 mb-4">Additional Verification</h3>

                    <div>
                      <Label htmlFor="ministryExamPercentage" className="text-base font-medium text-gray-700">
                        Ministry Exam Percentage:
                      </Label>
                      <Input
                        key={`ministryExamPercentage-${formKey}`}
                        id="ministryExamPercentage"
                        type="text"
                        min="0"
                        max="100"
                        value={formData.ministryExamPercentage}
                        onChange={(e) =>
                          handleDecimalScoreChange("ministryExamPercentage", e.target.value, 100)
                        }
                        placeholder="Enter Ministry Exam percentage (0-100)"
                        className="mt-2 h-11 md:h-12 text-base bg-white"
                      />
                      <p className="text-sm text-gray-500 mt-1">Allowed range: 0.00 to 100.00</p>
                    </div>
                  </section>

                  <div className="grid grid-cols-1 md:grid-cols-[1fr_auto] gap-3">
                    <Button
                      type="submit"
                      className="w-full bg-[#ef3131] hover:bg-red-600 h-12 text-lg font-semibold rounded-full shadow-lg hover:shadow-xl transition-all duration-200"
                      disabled={isLoading}
                    >
                      {isLoading ? (
                        <div className="flex items-center">
                          <div className="animate-spin rounded-full h-5 w-5 border-b-2 border-white mr-2"></div>
                          Registering Student...
                        </div>
                      ) : (
                        "Register Student"
                      )}
                    </Button>

                    <Button
                      type="button"
                      variant="outline"
                      className="h-12 border-gray-300"
                      onClick={() => resetForm()}
                    >
                      Clear Form
                    </Button>
                  </div>
                </form>
              </CardContent>
            </Card>

            <div className="space-y-6 xl:sticky xl:top-24">
              <Card className="border border-red-100 shadow-sm bg-white">
                <CardContent className="p-5">
                  <h3 className="text-base font-bold text-gray-900 mb-3">Submission Progress</h3>
                  <div className="h-2 bg-gray-100 rounded-full overflow-hidden">
                    <div
                      className="h-full bg-gradient-to-r from-[#ef3131] to-red-600 transition-all duration-300"
                      style={{ width: `${completionPercent}%` }}
                    ></div>
                  </div>
                  <p className="text-sm text-gray-700 mt-2">{completionPercent}% complete</p>
                  <p className="text-xs text-gray-500 mt-1">Date of birth status: {ageStatus}</p>
                </CardContent>
              </Card>

              <Card className="border border-indigo-100 shadow-sm bg-indigo-50/40">
                <CardContent className="p-5">
                  <h3 className="text-base font-bold text-indigo-900 mb-3">Identity Intelligence</h3>
                  {nationalIdInsights.isComplete ? (
                    <div className="space-y-2 text-sm">
                      <div className="flex justify-between">
                        <span className="text-indigo-700">Gov. Code Insight</span>
                        <span className="font-semibold text-indigo-900">{nationalIdInsights.governorate}</span>
                      </div>
                      <div className="flex justify-between">
                        <span className="text-indigo-700">DOB from National ID</span>
                        <span className="font-semibold text-indigo-900">
                          {nationalIdInsights.inferredDateString || "Invalid DOB segment"}
                        </span>
                      </div>
                      {calculatedAge !== "" && (
                        <div className="flex justify-between">
                          <span className="text-indigo-700">Calculated Age</span>
                          <span className="font-semibold text-indigo-900">{calculatedAge} years</span>
                        </div>
                      )}
                      <div className="pt-2 border-t border-indigo-200">
                        {!nationalIdInsights.isDatePartValid ? (
                          <span className="block rounded-md border border-red-300 bg-red-50 px-3 py-2 text-sm text-red-700 font-medium">
                            {nationalIdInsights.error}
                          </span>
                        ) : nationalIdInsights.isValid ? (
                          <p className="text-sm text-green-700 font-medium">
                            Official DOB from National ID meets admission policy.
                          </p>
                        ) : (
                          <span className="block rounded-md border border-red-300 bg-red-50 px-3 py-2 text-sm text-red-700 font-medium">
                            {nationalIdInsights.error}
                          </span>
                        )}
                      </div>
                    </div>
                  ) : (
                    <p className="text-sm text-gray-600">
                      Enter a full 14-digit National ID to unlock identity diagnostics.
                    </p>
                  )}
                </CardContent>
              </Card>

              <Card className="border border-emerald-100 shadow-sm bg-emerald-50/40">
                <CardContent className="p-5">
                  <h3 className="text-base font-bold text-emerald-900 mb-3">Validation Radar</h3>
                  <div className="space-y-2">
                    {validationRadar.map((item) => {
                      const badgeClass =
                        item.status === "ok"
                          ? "bg-green-100 text-green-700"
                          : item.status === "error"
                            ? "bg-red-100 text-red-700"
                            : "bg-amber-100 text-amber-700";
                      const badgeText =
                        item.status === "ok"
                          ? "OK"
                          : item.status === "error"
                            ? "Error"
                            : "Review";

                      return (
                        <div
                          key={item.label}
                          className="flex items-center justify-between text-sm bg-white/70 border border-emerald-100 rounded-md px-3 py-2"
                        >
                          <span className="text-gray-700">{item.label}</span>
                          <span
                            className={`text-xs font-semibold px-2 py-0.5 rounded-full ${badgeClass}`}
                          >
                            {badgeText}
                          </span>
                        </div>
                      );
                    })}
                  </div>
                </CardContent>
              </Card>

              <Card className="border border-gray-200 shadow-sm bg-white">
                <CardContent className="p-5 space-y-3">
                  <h3 className="text-base font-bold text-gray-900">Quick Actions</h3>
                  <Button
                    type="button"
                    onClick={async () => {
                      setIsStudentsModalOpen(true);
                      await loadStudents();
                    }}
                    className="w-full bg-[#ef3131] hover:bg-red-600"
                  >
                    Show Registered Students
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    className="w-full"
                    onClick={() => {
                      setSearchQuery("");
                      loadStudents();
                    }}
                  >
                    Refresh Student List
                  </Button>
                </CardContent>
              </Card>
            </div>
          </div>
        </div>
      </div>

      <Footer />

      {isStudentsModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4">
          <div
            className="absolute inset-0 bg-slate-900/60 backdrop-blur-sm"
            onClick={() => setIsStudentsModalOpen(false)}
          ></div>
          <div className="relative bg-white rounded-2xl shadow-2xl w-full max-w-4xl overflow-hidden border border-gray-200">
            <div className="flex items-center justify-between px-6 py-4 bg-gradient-to-r from-[#ef3131] to-red-600 text-white">
              <div>
                <h3 className="text-lg font-semibold">Registered Students</h3>
                <p className="text-xs text-white/85">Search by student name or national ID</p>
              </div>
              <button
                onClick={() => setIsStudentsModalOpen(false)}
                className="text-white/90 hover:text-white text-xl leading-none"
                aria-label="Close"
              >
                x
              </button>
            </div>

            <div className="p-6">
              <div className="mb-4 flex flex-col sm:flex-row gap-3">
                <input
                  type="text"
                  placeholder="Search by name or national ID"
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                  className="w-full h-11 rounded-md border border-gray-300 px-3 text-sm focus:outline-none focus:ring-2 focus:ring-[#ef3131]"
                />
                <Button
                  type="button"
                  variant="outline"
                  onClick={loadStudents}
                  className="h-11 whitespace-nowrap"
                >
                  Refresh
                </Button>
              </div>

              <div className="max-h-[50vh] overflow-auto rounded-md border">
                {isLoadingStudents ? (
                  <div className="flex items-center justify-center py-10">
                    <div className="animate-spin rounded-full h-8 w-8 border-b-2 border-[#ef3131]"></div>
                    <span className="ml-2 text-gray-600">Loading students...</span>
                  </div>
                ) : (
                  <table className="w-full text-left text-sm">
                    <thead className="sticky top-0 bg-gray-50 z-10">
                      <tr className="border-b">
                        <th className="py-3 px-3 font-semibold text-gray-700">Name</th>
                        <th className="py-3 px-3 font-semibold text-gray-700">National ID</th>
                        <th className="py-3 px-3 font-semibold text-gray-700">Access</th>
                      </tr>
                    </thead>
                    <tbody>
                      {filteredStudents.map((student) => (
                        <tr key={student.id} className="border-b hover:bg-gray-50">
                          <td className="py-2.5 px-3">{student.fullName || "-"}</td>
                          <td className="py-2.5 px-3 font-medium">{student.nationalId || "-"}</td>
                          <td className="py-2.5 px-3">
                            <Button
                              type="button"
                              variant="outline"
                              onClick={() => resetApplicantAccessCode(student.nationalId)}
                              className="h-8 text-xs"
                            >
                              Reset Code
                            </Button>
                          </td>
                        </tr>
                      ))}
                      {!isLoadingStudents && filteredStudents.length === 0 && (
                        <tr>
                          <td colSpan="3" className="py-8 text-center text-gray-500">
                            No students found
                          </td>
                        </tr>
                      )}
                    </tbody>
                  </table>
                )}
              </div>
            </div>

            <div className="px-6 py-4 border-t flex items-center justify-between bg-gray-50">
              <p className="text-xs text-gray-600">Total loaded: {students.length}</p>
              <button
                className="px-4 py-2 rounded-md bg-gray-100 hover:bg-gray-200 text-sm"
                onClick={() => setIsStudentsModalOpen(false)}
              >
                Close
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};

export default RegisterStudentPage;
