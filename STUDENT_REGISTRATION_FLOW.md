# Student Registration Flow - Branch: student-registration

## 📋 Overview
This branch implements the initial student registration and login flow for the admission system.

## 🔄 User Flow

### First Time Registration
1. **Student visits** `/student-registration`
2. **Student enters:**
   - National ID (14 digits)
   - Student Code
   - Unified Ministry Email
3. **System checks:** No existing account found
4. **System creates:**
   - New Account record
   - New AdmissionProfile record with StudentCode
5. **Student redirected to:** `/student-complete-data` (placeholder page)

### Returning Student (Already Registered)
1. **Student visits** `/student-registration`
2. **Student enters:** Same credentials (National ID + Student Code + Email)
3. **System checks:** Account exists and credentials match
4. **System checks completion status:**
   - If data **not completed** → Redirect to `/student-complete-data`
   - If data **completed** → Redirect to `/student-status`

## 🛠️ Technical Implementation

### Backend (ASP.NET Core)
- **Controller:** `StudentController.cs`
- **Endpoint:** `POST /api/Student/login`
- **Response:**
  ```json
  {
    "isFirstTime": true/false,
    "hasCompletedData": true/false,
    "nationalId": "12345678901234",
    "name": "Student Name",
    "message": "..."
  }
  ```

### Frontend (React)
- **Login Page:** `StudentRegistrationPage.jsx`
- **Complete Data Page:** `StudentCompleteDataPage.jsx` (placeholder)
- **Status Page:** `StudentStatusPage.jsx` (placeholder)

## 📊 Database Changes
- New accounts are created in `Account` table
- Student code is stored in `AdmissionProfile.StudentCode`
- Completion status is determined by checking if `AdmissionProfile.Location` is filled

## 🚀 Current Status
✅ Login page functional
✅ First-time registration creates account
✅ Returning users are authenticated
✅ Routing to appropriate pages
⏳ Complete Data form (coming in next branch)
⏳ Status dashboard (coming in next branch)
⏳ Admin review functionality (separate feature)

## 🎯 Next Steps
1. Implement the complete data form with all required fields
2. Add document upload functionality
3. Implement the status dashboard to show application state
4. Add admin review and messaging features

## 🔗 Routes
- `/student-registration` - Login/Registration page
- `/student-complete-data` - Complete application form
- `/student-status` - View application status and admin messages

## 🧪 Testing
To test the flow:
1. Navigate to http://localhost:5173/student-registration
2. Enter valid credentials (14-digit National ID, Student Code, Email)
3. First time: Creates account → Goes to Complete Data
4. Second time: Authenticates → Goes to Status or Complete Data depending on completion

## 📝 Notes
- Password is not required for student flow (set to "N/A")
- Session is issued using `ApplicantSessionService`
- Rate limiting is enabled on the login endpoint
- All student accounts are assigned the "Applicant" role
