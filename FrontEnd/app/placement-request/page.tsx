import type { Metadata } from "next";

import PlacementRequestClient from "./PlacementRequestClient";

export const metadata: Metadata = {
  title: "درخواست تعیین سطح",
  description: "فرم درخواست تعیین سطح رایگان؛ اطلاعات خود را وارد کنید تا با شما تماس بگیریم.",
};

export default function PlacementRequestPage() {
  return <PlacementRequestClient />;
}
