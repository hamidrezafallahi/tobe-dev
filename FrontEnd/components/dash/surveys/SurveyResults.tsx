"use client";

import { ListNavigation } from "@components/ui/ResponsiveList";
import { usePagedApi } from "@lib/usePagedApi";

import { ErrorNote, LoadingCards } from "@components/ui/kit";
import { useI18n } from "@lib/i18n/useI18n";
import type { SurveyReport } from "@models/surveys";

export default function SurveyResults({ classId }: { classId: string }) {
  const { t, num } = useI18n();
  const report = usePagedApi<NonNullable<SurveyReport["students"]>["records"][number], SurveyReport>(`MidcourseSurveys/${classId}/results`, { fresh: true, selectPage: data => data.students, keyOf: row => row.studentId });
  if (report.error) return <ErrorNote text={report.error} onRetry={() => void report.refetch()} />;
  const data = report.data ?? report.lastData;
  if (!data) return <LoadingCards n={2} />;
  const { students, results, responseCount } = data;
  const questions = new Map(results.map(result => [result.question.id, result.question]));
  return (
    <div className="grid max-w-4xl gap-4">
      <p className="font-semibold">{t("surveys.responses", { count: responseCount })}</p>
      {results.filter(result => result.buckets.length > 0).map(result => (
        <section key={result.question.id} className="grid gap-3 rounded-xl border border-(--line) bg-(--card) p-4">
          <h2 className="font-semibold">{result.question.prompt}</h2>
          {result.average != null ? <p className="text-sm text-(--muted)">{t("surveys.average", { value: result.average, maximum: result.question.maximum })}</p> : null}
          <ul className="m-0 grid list-none gap-2 p-0">
            {result.buckets.map(bucket => (
              <li key={bucket.label} className="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 gap-y-1">
                <span className="text-sm wrap-anywhere">{result.question.kind === "Choice" ? bucket.label : num(Number(bucket.label))}</span>
                <span className="text-sm tabular-nums">{num(bucket.count)}</span>
                <meter className="col-span-2 h-3 w-full accent-(--teal) [&::-webkit-meter-optimum-value]:bg-(--teal) [&::-moz-meter-bar]:bg-(--teal)"
                  min={0} max={Math.max(responseCount, 1)} value={bucket.count}
                  aria-label={`${bucket.label}: ${num(bucket.count)}`} />
              </li>
            ))}
          </ul>
        </section>
      ))}
      {report.rows.map(student => (
        <details key={student.studentId} className="rounded-xl border border-(--line) bg-(--card) p-4">
          <summary className="cursor-pointer font-semibold">{student.studentName}</summary>
          <dl className="mt-3 grid gap-2">
            {student.answers.map(answer => {
              const question = questions.get(answer.questionId);
              if (!question) return null;
              const value = answer.value ?? 0;
              return <div key={answer.questionId}>
                <dt className="text-sm font-semibold">{question.prompt}</dt>
                <dd dir="auto" className="whitespace-pre-wrap wrap-anywhere">{answer.text ?? (question.kind === "Choice" ? question.options[value - 1] : num(value))}</dd>
              </div>;
            })}
          </dl>
        </details>
      ))}
      {students ? <ListNavigation page={report.page} pages={report.pages} onPage={report.goTo} busy={report.isFetching} /> : null}
    </div>
  );
}
