using System.Globalization;

namespace SchoolAdmission.Services;

public static class NationalIdDobHelper
{
    public const string InvalidNationalIdMessage = "National ID must be 14 digits.";
    public const string InvalidDobSegmentMessage = "National ID does not contain a valid Date of Birth.";
    public const string AgePolicyErrorMessage = "Student must be 18 years or younger on October 1st of the current academic year.";

    public static bool TryExtractAndValidateDateOfBirth(
        string? nationalId,
        DateOnly referenceToday,
        out DateOnly dateOfBirth,
        out string errorMessage)
    {
        dateOfBirth = default;
        errorMessage = string.Empty;

        var id = nationalId?.Trim() ?? string.Empty;
        if (id.Length != 14 || !id.All(char.IsDigit))
        {
            errorMessage = InvalidNationalIdMessage;
            return false;
        }

        var centuryBase = id[0] switch
        {
            '2' => 1900,
            '3' => 2000,
            _ => 0
        };

        if (centuryBase == 0)
        {
            errorMessage = InvalidDobSegmentMessage;
            return false;
        }

        var year = int.Parse(id.AsSpan(1, 2), CultureInfo.InvariantCulture);
        var month = int.Parse(id.AsSpan(3, 2), CultureInfo.InvariantCulture);
        var day = int.Parse(id.AsSpan(5, 2), CultureInfo.InvariantCulture);
        var fullYear = centuryBase + year;

        if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(fullYear, month))
        {
            errorMessage = InvalidDobSegmentMessage;
            return false;
        }

        dateOfBirth = new DateOnly(fullYear, month, day);

        var currentYear = referenceToday.Year;
        var octoberFirst = new DateOnly(currentYear, 10, 1);
        if (referenceToday < octoberFirst)
        {
            octoberFirst = new DateOnly(currentYear - 1, 10, 1);
        }

        var minDate = new DateOnly(octoberFirst.Year - 18, 10, 1);
        var maxDate = new DateOnly(octoberFirst.Year - 1, 10, 1);

        if (dateOfBirth < minDate || dateOfBirth > maxDate)
        {
            errorMessage = AgePolicyErrorMessage;
            return false;
        }

        return true;
    }
}
