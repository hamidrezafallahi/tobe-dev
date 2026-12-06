export type SurveyQuestionKind = "Text" | "Choice" | "Rating" | "Score";

export interface SurveyQuestion {
  id: number;
  prompt: string;
  kind: SurveyQuestionKind;
  options: string[];
  maximum: number;
}

export interface SurveyPage<T> {
  records: T[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
}

export interface SurveyFormData {
  required: boolean;
  open: boolean;
  submitted: boolean;
  questions: SurveyQuestion[];
}

export interface SurveyAnswer {
  questionId: number;
  text?: string;
  value?: number;
}

export interface SurveyReport {
  responseCount: number;
  results: { question: SurveyQuestion; average?: number | null; buckets: { label: string; count: number }[] }[];
  students?: SurveyPage<{ studentId: number; studentName: string; answers: SurveyAnswer[] }> | null;
}

export interface SessionFeedbackItem {
  id: number;
  sessionId: number;
  classTitle: string;
  teacherName: string;
  sessionStartedAt: string;
  rating: number;
  tags: string[];
  comment?: string | null;
  createdAt: string;
}
