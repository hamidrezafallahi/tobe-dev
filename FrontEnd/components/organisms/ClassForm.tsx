"use client";

import { FormEvent, useState } from "react";

import Button from "@components/atoms/Button";
import Input from "@components/atoms/Input";
import { useCUDDataMutation } from "@services/apiService";

export default function ClassForm({
  onSaved,
}: {
  onSaved?: () => void;
}) {
  const [title, setTitle] = useState("");
  const [level, setLevel] = useState("");
  const [message, setMessage] = useState("");
  const [cud, { isLoading }] = useCUDDataMutation();

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setMessage("");
    const result = await cud({
      url: "Classes",
      method: "POST",
      body: { title, level },
      id: "All",
    });
    if ("data" in result && result.data?.isSuccess) {
      setTitle("");
      setLevel("");
      setMessage("کلاس ذخیره شد");
      onSaved?.();
    } else {
      setMessage("ذخیره ناموفق بود (بررسی API)");
    }
  }

  return (
    <form
      onSubmit={onSubmit}
      className="space-y-3 rounded-xl border border-[var(--color-border)] bg-white p-4"
    >
      <h3 className="font-medium text-[var(--color-ink)]">کلاس جدید</h3>
      <Input
        label="عنوان"
        value={title}
        onChange={(e) => setTitle(e.target.value)}
        required
      />
      <Input
        label="سطح"
        value={level}
        onChange={(e) => setLevel(e.target.value)}
        placeholder="مثلاً B1"
      />
      {message ? (
        <p className="text-sm text-[var(--color-ink-muted)]">{message}</p>
      ) : null}
      <Button type="submit" disabled={isLoading}>
        ذخیره
      </Button>
    </form>
  );
}
