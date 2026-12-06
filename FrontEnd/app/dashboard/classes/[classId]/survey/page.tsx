import SurveyPage from "@components/dash/surveys/SurveyPage";

export default async function Page({ params, searchParams }: {
  params: Promise<{ classId: string }>;
  searchParams: Promise<{ session?: string }>;
}) {
  const [{ classId }, { session }] = await Promise.all([params, searchParams]);
  return <SurveyPage classId={classId} sessionId={session && /^\d+$/.test(session) ? session : undefined} />;
}
