import { Link } from "react-router-dom";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/Card";
import Header from "../components/layout/Header";
import Footer from "../components/layout/Footer";

const StudentStatusPage = () => {
  return (
    <div className="min-h-screen bg-gray-50">
      <Header />

      <div className="py-12">
        <div className="max-w-4xl mx-auto px-4">
          <Link
            to="/student-registration"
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
            Back to Login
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
                    d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z"
                  />
                </svg>
              </div>
              <CardTitle className="text-2xl font-bold text-gray-900">
                Application Status
              </CardTitle>
              <p className="text-gray-500 font-light text-sm mt-1">
                Track your admission application progress and receive updates.
              </p>
            </CardHeader>

            <CardContent className="space-y-6 pt-6">
              <div className="bg-blue-50 border border-blue-200 rounded-lg p-4">
                <div className="flex items-start">
                  <svg
                    className="h-5 w-5 text-blue-600 mt-0.5 mr-3"
                    fill="none"
                    stroke="currentColor"
                    viewBox="0 0 24 24"
                  >
                    <path
                      strokeLinecap="round"
                      strokeLinejoin="round"
                      strokeWidth={2}
                      d="M13 16h-1v-4h-1m1-4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z"
                    />
                  </svg>
                  <div>
                    <h3 className="font-semibold text-blue-900 mb-1">
                      Status Dashboard Coming Soon
                    </h3>
                    <p className="text-sm text-blue-700">
                      Your application status and messages from the admin will be displayed here.
                      This feature is currently under development. You will be able to view:
                    </p>
                    <ul className="list-disc list-inside text-sm text-blue-700 mt-2 space-y-1">
                      <li>Current application status</li>
                      <li>Messages from admission staff</li>
                      <li>Next steps and requirements</li>
                      <li>Interview and exam schedules</li>
                    </ul>
                  </div>
                </div>
              </div>

              <div className="border rounded-lg p-6 bg-gray-50">
                <h3 className="font-semibold text-gray-900 mb-3 flex items-center">
                  <svg
                    className="h-5 w-5 text-green-600 mr-2"
                    fill="none"
                    stroke="currentColor"
                    viewBox="0 0 24 24"
                  >
                    <path
                      strokeLinecap="round"
                      strokeLinejoin="round"
                      strokeWidth={2}
                      d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z"
                    />
                  </svg>
                  Application Received
                </h3>
                <p className="text-sm text-gray-600">
                  Your application has been successfully submitted and is currently under review.
                  We will notify you of any updates.
                </p>
              </div>

              <div className="text-center pt-4">
                <p className="text-sm text-gray-500">
                  Thank you for your patience. Check back soon for updates on your application.
                </p>
              </div>
            </CardContent>
          </Card>
        </div>
      </div>

      <Footer />
    </div>
  );
};

export default StudentStatusPage;
