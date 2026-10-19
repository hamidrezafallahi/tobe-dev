"use client";

import { useState } from "react";

import { Icon } from "@components/ui/kit";

export default function CopyLink() {
  const [done, setDone] = useState(false);
  return (
    <button
      type="button"
      className="btn ghost sm"
      onClick={async () => {
        try {
          await navigator.clipboard.writeText(window.location.href);
          setDone(true);
          window.setTimeout(() => setDone(false), 2000);
        } catch {
          /* clipboard blocked: ignore */
        }
      }}
    >
      <Icon name={done ? "check" : "copy"} size="s" />
      {done ? "کپی شد" : "کپی پیوند"}
    </button>
  );
}
