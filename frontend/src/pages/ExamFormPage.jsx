import { Link, useParams } from "react-router";

import { useAuth } from "../auth/authContext.js";
import { ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import ExamForm from "./exams/ExamForm.jsx";
import "./ExamFormPage.css";

/**
 * /exams/new (create) and /exams/:examId/edit (edit before any student has started).
 * An admin creates the exam for an examiner, so the examiners are loaded for admins only.
 */
export default function ExamFormPage() {
  const { examId } = useParams();
  const { user } = useAuth();
  const subjects = useApi("/subjects");
  const students = useApi("/exams/assignable-students");
  const examiners = useApi(user.role === "Admin" && !examId ? "/users?role=Examiner" : null);
  const exam = useApi(examId ? `/exams/${examId}` : null);
  const title = examId ? "Edit exam" : "Create exam";

  if (subjects.loading || students.loading || examiners.loading || exam.loading) {
    return <Loading />;
  }
  const loadError = subjects.error ?? students.error ?? examiners.error ?? exam.error;
  if (loadError) {
    return (
      <>
        <PageHeader title={title} />
        <ErrorAlert error={loadError} />
      </>
    );
  }

  if (exam.data?.exam.attemptCount > 0) {
    return (
      <>
        <PageHeader title={title} subtitle={exam.data.exam.title} />
        <div className="alert alert-warning">
          Students have already started this exam, so it can no longer be edited. You can still
          manage students and publish results on the exam page.
        </div>
        <Link to={`/exams/${examId}`} className="btn">
          Back to exam
        </Link>
      </>
    );
  }

  return (
    <>
      <PageHeader
        title={title}
        subtitle={
          exam.data ? exam.data.exam.title : "Schedule an exam, pick questions and assign students."
        }
      />
      <ExamForm
        key={examId ?? "new"}
        exam={exam.data}
        subjects={subjects.data}
        students={students.data}
        examiners={examiners.data?.filter((examiner) => examiner.isActive) ?? []}
      />
    </>
  );
}
