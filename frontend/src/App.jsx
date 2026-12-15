import { Navigate, Route, Routes } from "react-router";

import { homePathFor, useAuth } from "./auth/authContext.js";
import { Layout } from "./components/Layout.jsx";
import { RequireRole } from "./components/RequireRole.jsx";
import { EmptyState, Loading } from "./components/ui.jsx";
import ActivityLogsPage from "./pages/ActivityLogsPage.jsx";
import DashboardPage from "./pages/DashboardPage.jsx";
import ExamDetailPage from "./pages/ExamDetailPage.jsx";
import ExamFormPage from "./pages/ExamFormPage.jsx";
import ExamsPage from "./pages/ExamsPage.jsx";
import LoginPage from "./pages/LoginPage.jsx";
import MyExamsPage from "./pages/MyExamsPage.jsx";
import MyResultsPage from "./pages/MyResultsPage.jsx";
import QuestionsPage from "./pages/QuestionsPage.jsx";
import ResultsPage from "./pages/ResultsPage.jsx";
import StudentGroupsPage from "./pages/StudentGroupsPage.jsx";
import SubjectsPage from "./pages/SubjectsPage.jsx";
import TakeExamPage from "./pages/TakeExamPage.jsx";
import UsersPage from "./pages/UsersPage.jsx";

const STAFF = ["Admin", "Examiner"];

function HomeRedirect() {
  const { user, loading } = useAuth();
  if (loading) {
    return <Loading />;
  }
  return <Navigate to={user ? homePathFor(user.role) : "/login"} replace />;
}

function guard(roles, element) {
  return <RequireRole roles={roles}>{element}</RequireRole>;
}

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/" element={<HomeRedirect />} />

      {/* The exam screen is full-page, without the navigation bar. */}
      <Route path="/my-exams/:examId/take" element={guard(["Student"], <TakeExamPage />)} />

      <Route element={guard(null, <Layout />)}>
        <Route path="/dashboard" element={guard(STAFF, <DashboardPage />)} />
        <Route path="/users" element={guard(["Admin"], <UsersPage />)} />
        <Route path="/student-groups" element={guard(["Admin"], <StudentGroupsPage />)} />
        <Route path="/subjects" element={guard(STAFF, <SubjectsPage />)} />
        <Route path="/questions" element={guard(STAFF, <QuestionsPage />)} />
        <Route path="/exams" element={guard(STAFF, <ExamsPage />)} />
        <Route path="/exams/new" element={guard(STAFF, <ExamFormPage />)} />
        <Route path="/exams/:examId" element={guard(STAFF, <ExamDetailPage />)} />
        <Route path="/exams/:examId/edit" element={guard(STAFF, <ExamFormPage />)} />
        <Route path="/results" element={guard(STAFF, <ResultsPage />)} />
        <Route path="/activity" element={guard(STAFF, <ActivityLogsPage />)} />
        <Route path="/my-exams" element={guard(["Student"], <MyExamsPage />)} />
        <Route path="/my-results" element={guard(["Student"], <MyResultsPage />)} />
        <Route path="*" element={<EmptyState title="Page not found" />} />
      </Route>
    </Routes>
  );
}
