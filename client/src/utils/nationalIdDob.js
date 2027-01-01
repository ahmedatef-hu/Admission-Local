export const GOVERNORATE_MAP = {
  "01": "Cairo",
  "02": "Alexandria",
  "03": "Port Said",
  "04": "Suez",
  "11": "Damietta",
  "12": "Dakahlia",
  "13": "Sharqia",
  "14": "Qalyubia",
  "15": "Kafr El Sheikh",
  "16": "Gharbia",
  "17": "Monufia",
  "18": "Beheira",
  "19": "Ismailia",
  "21": "Giza",
  "22": "Beni Suef",
  "23": "Fayoum",
  "24": "Minya",
  "25": "Assiut",
  "26": "Sohag",
  "27": "Qena",
  "28": "Aswan",
  "29": "Luxor",
  "31": "Red Sea",
  "32": "New Valley",
  "33": "Matrouh",
  "34": "North Sinai",
  "35": "South Sinai",
  "88": "Outside Egypt",
};

const parseIsoDateLocal = (dateValue) => {
  if (!dateValue) return null;

  if (dateValue instanceof Date) {
    if (Number.isNaN(dateValue.getTime())) return null;
    return new Date(dateValue.getFullYear(), dateValue.getMonth(), dateValue.getDate());
  }

  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(String(dateValue).trim());
  if (match) {
    const year = Number(match[1]);
    const month = Number(match[2]);
    const day = Number(match[3]);
    const parsed = new Date(year, month - 1, day);
    if (
      parsed.getFullYear() !== year ||
      parsed.getMonth() + 1 !== month ||
      parsed.getDate() !== day
    ) {
      return null;
    }
    return parsed;
  }

  const fallback = new Date(dateValue);
  if (Number.isNaN(fallback.getTime())) return null;
  return new Date(fallback.getFullYear(), fallback.getMonth(), fallback.getDate());
};

export const analyzeNationalId = (nationalId) => {
  const id = String(nationalId ?? "");
  if (!/^\d{14}$/.test(id)) {
    return {
      isComplete: false,
      isDatePartValid: false,
      inferredDateString: null,
      governorate: null,
    };
  }

  const centuryDigit = id[0];
  const centuryBase = centuryDigit === "2" ? 1900 : centuryDigit === "3" ? 2000 : null;
  const year = Number(id.slice(1, 3));
  const month = Number(id.slice(3, 5));
  const day = Number(id.slice(5, 7));
  const governorateCode = id.slice(7, 9);
  const governorate = GOVERNORATE_MAP[governorateCode] || `Code ${governorateCode}`;

  if (!centuryBase) {
    return {
      isComplete: true,
      isDatePartValid: false,
      inferredDateString: null,
      governorate,
    };
  }

  const fullYear = centuryBase + year;
  const dobDate = new Date(fullYear, month - 1, day);
  const isDatePartValid =
    dobDate.getFullYear() === fullYear &&
    dobDate.getMonth() + 1 === month &&
    dobDate.getDate() === day;

  const inferredDateString = isDatePartValid
    ? `${fullYear.toString().padStart(4, "0")}-${String(month).padStart(2, "0")}-${String(day).padStart(2, "0")}`
    : null;

  return {
    isComplete: true,
    isDatePartValid,
    inferredDateString,
    governorate,
  };
};

export const evaluateDateOfBirth = (dateValue, referenceToday = new Date()) => {
  if (!dateValue) {
    return { isValid: false, error: "Date of Birth is required" };
  }

  const dateOfBirth = parseIsoDateLocal(dateValue);
  if (!dateOfBirth) {
    return { isValid: false, error: "Please enter a valid date" };
  }

  const today = parseIsoDateLocal(referenceToday) || new Date();
  const currentYear = today.getFullYear();
  const octoberFirst = new Date(currentYear, 9, 1);

  if (today < octoberFirst) {
    octoberFirst.setFullYear(currentYear - 1);
  }

  const minDate = new Date(octoberFirst.getFullYear() - 18, 9, 1);
  const maxDate = new Date(octoberFirst.getFullYear() - 1, 9, 1);

  if (dateOfBirth < minDate || dateOfBirth > maxDate) {
    return {
      isValid: false,
      error:
        "Student must be 18 years or younger on October 1st of the current academic year",
    };
  }

  return { isValid: true, error: null };
};

export const evaluateNationalIdDob = (nationalId, referenceToday = new Date()) => {
  const insights = analyzeNationalId(nationalId);

  if (!insights.isComplete) {
    return {
      ...insights,
      isValid: false,
      status: "review",
      error: "Date of Birth is required",
    };
  }

  if (!insights.isDatePartValid || !insights.inferredDateString) {
    return {
      ...insights,
      isValid: false,
      status: "error",
      error: "National ID does not contain a valid Date of Birth",
    };
  }

  const dobEvaluation = evaluateDateOfBirth(insights.inferredDateString, referenceToday);
  return {
    ...insights,
    isValid: dobEvaluation.isValid,
    status: dobEvaluation.isValid ? "ok" : "error",
    error: dobEvaluation.error,
  };
};

export const calculateAgeYears = (dateValue, referenceToday = new Date()) => {
  const birth = parseIsoDateLocal(dateValue);
  if (!birth) return "";

  const today = parseIsoDateLocal(referenceToday) || new Date();
  let years = today.getFullYear() - birth.getFullYear();
  const monthDiff = today.getMonth() - birth.getMonth();
  const dayDiff = today.getDate() - birth.getDate();

  if (monthDiff < 0 || (monthDiff === 0 && dayDiff < 0)) {
    years -= 1;
  }

  return years.toString();
};
