import type { Exam, ExamAnalytics, ExamContent, ExamResult, ExamSession, ImportResult, SessionInput } from '../types/exam';

const apiBase = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '');

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`${apiBase}/api${path}`, init);
  } catch {
    throw new Error('Không kết nối được máy chủ API (/api). Hãy kiểm tra Backend đang chạy tại https://localhost:44311.');
  }
  if (!response.ok) {
    const detail = await response.text().catch(() => '');
    if (response.status === 404) {
      throw new Error(`HTTP 404: Không tìm thấy endpoint ${apiBase}/api${path}. Hãy kiểm tra Backend và cấu hình Vite proxy.`);
    }
    throw new Error(detail || `Yêu cầu thất bại (${response.status}).`);
  }
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}

export const examApi = {
  listExams: (publishedOnly = false) => request<Exam[]>(`/exams${publishedOnly ? '?status=published' : ''}`),
  getExamContent: (examId: string) => request<ExamContent>(`/exams/${encodeURIComponent(examId)}/content`),
  updateQuestion: (examId: string, question: import('../types/exam').Question) => request<void>(`/exams/${encodeURIComponent(examId)}/questions/${question.no}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(question) }),
  setExamActive: (examId: string, active: boolean) => request<void>(`/exams/${encodeURIComponent(examId)}/availability`, { method: 'PATCH', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ active }) }),
  importDocx: (file: File) => { const body = new FormData(); body.append('file', file); return request<ImportResult>('/exams/import', { method: 'POST', body }); },
  publishExam: (examId: string, session: SessionInput) => request<void>(`/exams/${encodeURIComponent(examId)}/sessions`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(session) }),
  getAnalytics: (examId: string) => request<ExamAnalytics>(`/exams/${encodeURIComponent(examId)}/analytics`),
  listSessions: () => request<ExamSession[]>('/sessions'),
  startAttempt: (examId: string) => request<{ attemptId: string; startedAt: string; durationMinutes: number }>(`/exams/${encodeURIComponent(examId)}/attempts`, { method: 'POST' }),
  saveAnswer: (attemptId: string, questionNo: number, answerKey: string | null) => request<void>(`/attempts/${encodeURIComponent(attemptId)}/answers/${questionNo}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ answerKey }) }),
  submitAttempt: (attemptId: string, autoSubmitted: boolean) => request<ExamResult>(`/attempts/${encodeURIComponent(attemptId)}/submit`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ autoSubmitted }) }),
};
