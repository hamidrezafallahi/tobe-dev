import LoginForm from "@components/organisms/LoginForm";
import PublicLayout from "@components/templates/PublicLayout";

export default function LoginPage() {
  return (
    <PublicLayout>
      <div className="mx-auto max-w-6xl px-4 py-8 sm:py-12">
        <LoginForm />
      </div>
    </PublicLayout>
  );
}
