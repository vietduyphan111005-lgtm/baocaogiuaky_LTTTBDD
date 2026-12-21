export const READING_QUESTION_START = 101;
export const READING_QUESTION_COUNT = 100;
export const READING_QUESTION_END = READING_QUESTION_START + READING_QUESTION_COUNT - 1;
export function getPartNumber(questionNo: number): 5 | 6 | 7 | null {
  if (questionNo >= 101 && questionNo <= 130) return 5;
  if (questionNo >= 131 && questionNo <= 146) return 6;
  if (questionNo >= 147 && questionNo <= 200) return 7;
  return null;
}
export function getPartQuestionNumbers(part: 5 | 6 | 7): number[] {
  const [start, end] = part === 5 ? [101, 130] : part === 6 ? [131, 146] : [147, 200];
  return Array.from({ length: end - start + 1 }, (_, index) => start + index);
}
