"use client";



import Link from "next/link";

import { FormEvent, useState } from "react";

import { useParams } from "next/navigation";



import Button from "@components/atoms/Button";

import DashboardLayout from "@components/templates/DashboardLayout";

import type {

  ClassItem,

  ClassLearningPathModule,

  ClassModuleContentItem,

  GrammarLessonApi,

  LibraryItemApi,

} from "@models/index";
import { isModuleGrammar, isModuleExternal } from "@models/index";
import { useCUDDataMutation, useGetData } from "@services/apiService";

import { hasStaffAccess } from "@lib/utils";

import { useAppSelector } from "@store/index";



export default function ClassModulesPage() {

  const params = useParams();

  const classId = String(params.classId ?? "");

  const role = useAppSelector((s) => s.auth.role);

  const canManage =

    hasStaffAccess(role) || role === "Teacher";



  const [title, setTitle] = useState("");

  const [message, setMessage] = useState("");

  const [busyId, setBusyId] = useState<string | null>(null);

  const [libraryPick, setLibraryPick] = useState<Record<number, string>>({});

  const [grammarPick, setGrammarPick] = useState<Record<number, string>>({});

  const [externalTitle, setExternalTitle] = useState<Record<number, string>>({});

  const [externalUrl, setExternalUrl] = useState<Record<number, string>>({});



  const { data: classData } = useGetData<ClassItem>({

    url: `Classes/${classId}`,

    id: classId,

    skip: !classId,

  });

  const { data: pathData, refetch, isLoading } = useGetData<ClassLearningPathModule[]>({

    url: `Modules/learning-path?classId=${encodeURIComponent(classId)}`,

    id: `path-${classId}`,

    skip: !classId || !canManage,

  });

  const { data: libraryData } = useGetData<LibraryItemApi[]>({

    url: "Library",

    id: "library-all",

    skip: !canManage,

  });

  const grammarUrl = hasStaffAccess(role) ? "Grammar/admin/all" : "Grammar";

  const { data: grammarData } = useGetData<GrammarLessonApi[]>({

    url: grammarUrl,

    id: `grammar-${grammarUrl}`,

    skip: !canManage,

  });

  const [cud, { isLoading: saving }] = useCUDDataMutation();



  const cls = classData?.data;

  const modules = Array.isArray(pathData?.data) ? pathData.data : [];

  const libraryItems = Array.isArray(libraryData?.data) ? libraryData.data : [];

  const grammarLessons = Array.isArray(grammarData?.data) ? grammarData.data : [];



  async function onCreate(e: FormEvent) {

    e.preventDefault();

    setMessage("");

    if (!title.trim()) {

      setMessage("عنوان ماژول را وارد کنید");

      return;

    }

    const result = await cud({

      url: "Modules",

      method: "POST",

      body: { classId: Number(classId), title: title.trim() },

      id: classId,

    });

    if ("data" in result && result.data?.isSuccess) {

      setTitle("");

      await refetch();

    } else {

      const err = "data" in result ? result.data?.error : null;

      setMessage(err || "ایجاد ماژول ناموفق بود");

    }

  }



  async function togglePublish(module: ClassLearningPathModule) {

    setMessage("");

    setBusyId(`pub-${module.id}`);

    try {

      const result = await cud({

        url: `Modules/${module.id}`,

        method: "PUT",

        body: { title: module.title, isPublished: !module.isPublished },

        id: classId,

      });

      if ("data" in result && result.data?.isSuccess) {

        await refetch();

      } else {

        const err = "data" in result ? result.data?.error : null;

        setMessage(err || "به‌روزرسانی ناموفق بود");

      }

    } finally {

      setBusyId(null);

    }

  }



  async function moveModule(index: number, direction: -1 | 1) {

    const target = index + direction;

    if (target < 0 || target >= modules.length) return;

    const reordered = [...modules];

    const [item] = reordered.splice(index, 1);

    reordered.splice(target, 0, item);

    setBusyId(`move-${item.id}`);

    try {

      const result = await cud({

        url: "Modules/reorder",

        method: "PUT",

        body: {

          classId: Number(classId),

          moduleIds: reordered.map((m) => m.id),

        },

        id: classId,

      });

      if ("data" in result && result.data?.isSuccess) {

        await refetch();

      } else {

        const err = "data" in result ? result.data?.error : null;

        setMessage(err || "مرتب‌سازی ناموفق بود");

      }

    } finally {

      setBusyId(null);

    }

  }



  async function deleteModule(moduleId: number) {

    setMessage("");

    setBusyId(`del-${moduleId}`);

    try {

      const result = await cud({

        url: `Modules/${moduleId}`,

        method: "DELETE",

        body: {},

        id: classId,

      });

      if ("data" in result && result.data?.isSuccess) {

        await refetch();

      } else {

        const err = "data" in result ? result.data?.error : null;

        setMessage(err || "حذف ناموفق بود");

      }

    } finally {

      setBusyId(null);

    }

  }



  async function linkLibrary(moduleId: number) {

    const raw = libraryPick[moduleId];

    if (!raw) return;

    setBusyId(`lib-${moduleId}`);

    try {

      const result = await cud({

        url: `Modules/${moduleId}/items/library`,

        method: "POST",

        body: { libraryItemId: Number(raw) },

        id: classId,

      });

      if ("data" in result && result.data?.isSuccess) {

        setLibraryPick((p) => ({ ...p, [moduleId]: "" }));

        await refetch();

      } else {

        const err = "data" in result ? result.data?.error : null;

        setMessage(err || "افزودن فایل کتابخانه ناموفق بود");

      }

    } finally {

      setBusyId(null);

    }

  }



  async function linkGrammar(moduleId: number) {

    const raw = grammarPick[moduleId];

    if (!raw) return;

    setBusyId(`gr-${moduleId}`);

    try {

      const result = await cud({

        url: `Modules/${moduleId}/items/grammar`,

        method: "POST",

        body: { grammarLessonId: Number(raw) },

        id: classId,

      });

      if ("data" in result && result.data?.isSuccess) {

        setGrammarPick((p) => ({ ...p, [moduleId]: "" }));

        await refetch();

      } else {

        const err = "data" in result ? result.data?.error : null;

        setMessage(err || "افزودن درس گرامر ناموفق بود");

      }

    } finally {

      setBusyId(null);

    }

  }



  async function linkExternal(moduleId: number) {

    const title = (externalTitle[moduleId] ?? "").trim();

    const url = (externalUrl[moduleId] ?? "").trim();

    if (!title || !url) return;

    setBusyId(`ext-${moduleId}`);

    try {

      const result = await cud({

        url: `Modules/${moduleId}/items/external`,

        method: "POST",

        body: { title, url },

        id: classId,

      });

      if ("data" in result && result.data?.isSuccess) {

        setExternalTitle((p) => ({ ...p, [moduleId]: "" }));

        setExternalUrl((p) => ({ ...p, [moduleId]: "" }));

        await refetch();

      } else {

        const err = "data" in result ? result.data?.error : null;

        setMessage(err || "افزودن لینک خارجی ناموفق بود");

      }

    } finally {

      setBusyId(null);

    }

  }



  async function removeItem(itemId: number) {

    setBusyId(`item-${itemId}`);

    try {

      const result = await cud({

        url: `Modules/items/${itemId}`,

        method: "DELETE",

        body: {},

        id: classId,

      });

      if ("data" in result && result.data?.isSuccess) {

        await refetch();

      } else {

        const err = "data" in result ? result.data?.error : null;

        setMessage(err || "حذف آیتم ناموفق بود");

      }

    } finally {

      setBusyId(null);

    }

  }



  async function moveItem(

    moduleId: number,

    items: ClassModuleContentItem[],

    index: number,

    direction: -1 | 1

  ) {

    const target = index + direction;

    if (target < 0 || target >= items.length) return;

    const reordered = [...items];

    const [item] = reordered.splice(index, 1);

    reordered.splice(target, 0, item);

    setBusyId(`item-move-${item.id}`);

    try {

      const result = await cud({

        url: `Modules/${moduleId}/items/reorder`,

        method: "PUT",

        body: { itemIds: reordered.map((i) => i.id) },

        id: classId,

      });

      if ("data" in result && result.data?.isSuccess) {

        await refetch();

      } else {

        const err = "data" in result ? result.data?.error : null;

        setMessage(err || "مرتب‌سازی آیتم ناموفق بود");

      }

    } finally {

      setBusyId(null);

    }

  }



  if (!canManage) {

    return (

      <DashboardLayout title="ماژول‌های کلاس">

        <p className="text-sm text-[var(--color-ink-muted)]">

          دسترسی به این صفحه ندارید.

        </p>

      </DashboardLayout>

    );

  }



  return (

    <DashboardLayout title="ماژول‌های کلاس">

      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">

        <div>

          <p className="font-medium text-[var(--color-ink)]">

            {cls?.title ?? `کلاس #${classId}`}

          </p>

          <p className="text-sm text-[var(--color-ink-muted)]">

            مسیر یادگیری — ماژول‌ها و محتوای کتابخانه/گرامر

          </p>

        </div>

        <div className="flex flex-wrap gap-2">

          <Link href={`/dashboard/classes/${classId}/learn`}>

            <Button size="sm" variant="outline">

              پیش‌نمایش مسیر

            </Button>

          </Link>

          <Link href="/dashboard/classes">

            <Button size="sm" variant="outline">

              بازگشت به کلاس‌ها

            </Button>

          </Link>

        </div>

      </div>



      <form

        onSubmit={(e) => void onCreate(e)}

        className="mb-6 flex flex-wrap items-end gap-3 rounded-xl border border-[var(--color-border)] bg-white p-4"

      >

        <label className="flex min-w-0 flex-1 flex-col gap-1 text-sm">

          <span className="font-medium text-[var(--color-ink)]">ماژول جدید</span>

          <input

            className="rounded-lg border border-[var(--color-border)] px-3 py-2"

            value={title}

            onChange={(e) => setTitle(e.target.value)}

            placeholder="مثلاً هفته ۱ — گرامر"

          />

        </label>

        <Button type="submit" disabled={saving || !title.trim()}>

          افزودن

        </Button>

      </form>



      {message ? (

        <p className="mb-3 text-sm text-[var(--color-ink-muted)]">{message}</p>

      ) : null}



      {isLoading ? (

        <p className="text-sm text-[var(--color-ink-muted)]">در حال بارگذاری…</p>

      ) : modules.length === 0 ? (

        <p className="text-sm text-[var(--color-ink-muted)]">

          هنوز ماژولی نیست — اولین ماژول را بسازید.

        </p>

      ) : (

        <div className="space-y-4">

          {modules.map((mod, index) => (

            <div

              key={mod.id}

              className="rounded-xl border border-[var(--color-border)] bg-white p-4"

            >

              <div className="flex flex-wrap items-center justify-between gap-3">

                <div>

                  <p className="font-medium">

                    #{mod.sortOrder} · {mod.title}

                  </p>

                  <p className="text-sm text-[var(--color-ink-muted)]">

                    {mod.isPublished ? "منتشر شده" : "پیش‌نویس"}

                  </p>

                </div>

                <div className="flex flex-wrap gap-2">

                  <Button

                    size="sm"

                    variant="outline"

                    disabled={index === 0 || busyId !== null}

                    onClick={() => void moveModule(index, -1)}

                  >

                    ↑

                  </Button>

                  <Button

                    size="sm"

                    variant="outline"

                    disabled={index === modules.length - 1 || busyId !== null}

                    onClick={() => void moveModule(index, 1)}

                  >

                    ↓

                  </Button>

                  <Button

                    size="sm"

                    variant="outline"

                    disabled={busyId === `pub-${mod.id}`}

                    onClick={() => void togglePublish(mod)}

                  >

                    {mod.isPublished ? "پیش‌نویس" : "انتشار"}

                  </Button>

                  <Button

                    size="sm"

                    variant="danger"

                    disabled={busyId === `del-${mod.id}`}

                    onClick={() => void deleteModule(mod.id)}

                  >

                    حذف

                  </Button>

                </div>

              </div>



              <div className="mt-4 space-y-2 border-t border-[var(--color-border)] pt-4">

                <p className="text-sm font-medium text-[var(--color-ink)]">محتوا</p>

                {mod.items.length === 0 ? (

                  <p className="text-sm text-[var(--color-ink-muted)]">بدون آیتم</p>

                ) : (

                  mod.items.map((item, itemIndex) => (

                    <div

                      key={item.id}

                      className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-[var(--color-border)] px-3 py-2"

                    >

                      <div>

                        <p className="text-sm">

                          {item.sortOrder}. {item.title}

                        </p>

                        <p className="text-xs text-[var(--color-ink-muted)]">

                          {isModuleGrammar(item.contentType)

                            ? "گرامر"

                            : isModuleExternal(item.contentType)

                              ? "لینک خارجی"

                              : "کتابخانه"}

                          {isModuleGrammar(item.contentType) && item.isPublished === false

                            ? " · پیش‌نویس"

                            : ""}

                        </p>

                      </div>

                      <div className="flex gap-2">

                        <Button

                          size="sm"

                          variant="outline"

                          disabled={itemIndex === 0 || busyId !== null}

                          onClick={() =>

                            void moveItem(mod.id, mod.items, itemIndex, -1)

                          }

                        >

                          ↑

                        </Button>

                        <Button

                          size="sm"

                          variant="outline"

                          disabled={

                            itemIndex === mod.items.length - 1 || busyId !== null

                          }

                          onClick={() =>

                            void moveItem(mod.id, mod.items, itemIndex, 1)

                          }

                        >

                          ↓

                        </Button>

                        <Button

                          size="sm"

                          variant="danger"

                          disabled={busyId === `item-${item.id}`}

                          onClick={() => void removeItem(item.id)}

                        >

                          حذف

                        </Button>

                      </div>

                    </div>

                  ))

                )}



                <div className="mt-3 flex flex-wrap items-end gap-2">

                  <label className="text-sm">

                    <span className="mb-1 block text-[var(--color-ink-muted)]">

                      افزودن از کتابخانه

                    </span>

                    <select

                      className="min-w-0 w-full max-w-full rounded-lg border border-[var(--color-border)] px-2 py-1.5"

                      value={libraryPick[mod.id] ?? ""}

                      onChange={(e) =>

                        setLibraryPick((p) => ({ ...p, [mod.id]: e.target.value }))

                      }

                    >

                      <option value="">انتخاب…</option>

                      {libraryItems.map((lib) => (

                        <option key={lib.id} value={String(lib.id)}>

                          {lib.title}

                        </option>

                      ))}

                    </select>

                  </label>

                  <Button

                    size="sm"

                    disabled={!libraryPick[mod.id] || busyId === `lib-${mod.id}`}

                    onClick={() => void linkLibrary(mod.id)}

                  >

                    افزودن

                  </Button>



                  <label className="text-sm">

                    <span className="mb-1 block text-[var(--color-ink-muted)]">

                      افزودن درس گرامر

                    </span>

                    <select

                      className="min-w-0 w-full max-w-full rounded-lg border border-[var(--color-border)] px-2 py-1.5"

                      value={grammarPick[mod.id] ?? ""}

                      onChange={(e) =>

                        setGrammarPick((p) => ({ ...p, [mod.id]: e.target.value }))

                      }

                    >

                      <option value="">انتخاب…</option>

                      {grammarLessons.map((g) => (

                        <option key={g.id} value={String(g.id)}>

                          {g.title}

                          {g.isPublished === false ? " (پیش‌نویس)" : ""}

                        </option>

                      ))}

                    </select>

                  </label>

                  <Button

                    size="sm"

                    disabled={!grammarPick[mod.id] || busyId === `gr-${mod.id}`}

                    onClick={() => void linkGrammar(mod.id)}

                  >

                    افزودن

                  </Button>

                  <label className="text-sm">

                    <span className="mb-1 block text-[var(--color-ink-muted)]">

                      عنوان لینک

                    </span>

                    <input

                      className="min-w-0 w-full max-w-full rounded-lg border border-[var(--color-border)] px-2 py-1.5"

                      value={externalTitle[mod.id] ?? ""}

                      onChange={(e) =>

                        setExternalTitle((p) => ({ ...p, [mod.id]: e.target.value }))

                      }

                      placeholder="BBC Learning"

                    />

                  </label>

                  <label className="text-sm">

                    <span className="mb-1 block text-[var(--color-ink-muted)]">

                      آدرس URL

                    </span>

                    <input

                      className="min-w-0 w-full max-w-full rounded-lg border border-[var(--color-border)] px-2 py-1.5"

                      value={externalUrl[mod.id] ?? ""}

                      onChange={(e) =>

                        setExternalUrl((p) => ({ ...p, [mod.id]: e.target.value }))

                      }

                      placeholder="https://"

                    />

                  </label>

                  <Button

                    size="sm"

                    disabled={

                      !(externalTitle[mod.id] ?? "").trim() ||

                      !(externalUrl[mod.id] ?? "").trim() ||

                      busyId === `ext-${mod.id}`

                    }

                    onClick={() => void linkExternal(mod.id)}

                  >

                    افزودن لینک

                  </Button>

                </div>

              </div>

            </div>

          ))}

        </div>

      )}

    </DashboardLayout>

  );

}

