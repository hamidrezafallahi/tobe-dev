import { createApi } from "@reduxjs/toolkit/query/react";

import { customBaseQuery } from "@services/customBaseQuery";
import type { ApiResponse } from "@models/index";

const API_TAG_TYPES = [
  "user",
  "users",
  "class",
  "classes",
  "schedule",
  "schedules",
  "grammar",
  "contentlanguages",
  "library",
  "session",
  "livesessions",
  "identity",
  "terms",
  "programs",
  "courses",
  "levels",
  "occurrences",
] as const;

type ApiTagType = (typeof API_TAG_TYPES)[number];

function tagFromUrl(url: string): ApiTagType {
  const raw = url.split("/").filter(Boolean)[0]?.toLowerCase() || "session";
  return (API_TAG_TYPES as readonly string[]).includes(raw)
    ? (raw as ApiTagType)
    : "session";
}

export const apiService = createApi({
  reducerPath: "apiService",
  baseQuery: customBaseQuery,
  tagTypes: [...API_TAG_TYPES],
  endpoints: (builder) => ({
    get: builder.query<
      ApiResponse<unknown>,
      {
        url: string;
        body?: unknown;
        id?: number | string;
        method?: "GET" | "POST" | "DELETE" | "PUT";
      }
    >({
      query: ({ url, body, method = "GET" }) => ({
        url,
        method,
        body,
      }),
      providesTags: (_result, _error, { url, id }) => [
        { type: tagFromUrl(url), id: id ?? "All" },
      ],
    }),

    CUDData: builder.mutation<
      ApiResponse<unknown>,
      {
        url: string;
        body?: unknown;
        id?: number | string;
        method?: "GET" | "POST" | "DELETE" | "PUT" | "PATCH";
      }
    >({
      query: ({ url, body, method = "POST" }) => ({
        url,
        method,
        body,
      }),
      invalidatesTags: (result, _error, { url, id }) => {
        if (!result?.isSuccess) return [];
        return [{ type: tagFromUrl(url), id: id ?? "All" }];
      },
    }),
  }),
});

export const { useGetQuery, useCUDDataMutation } = apiService;

export function useGetData<T>(opts: {
  url: string;
  body?: unknown;
  method?: "GET" | "POST" | "DELETE" | "PUT";
  id?: number | string;
  skip?: boolean;
  /** Always ask the API on mount and on every argument change, and again each minute, instead of reusing the cache. */
  fresh?: boolean;
}) {
  const { data, ...rest } = useGetQuery(
    {
      url: opts.url,
      body: opts.body,
      method: opts.method ?? "GET",
      id: opts.id ?? "All",
    },
    {
      skip: opts.skip,
      ...(opts.fresh ? { refetchOnMountOrArgChange: true, pollingInterval: 60_000 } : {}),
      selectFromResult: (result) => ({
        ...result,
        data: result.data as ApiResponse<T> | undefined,
      }),
    }
  );

  return { data, ...rest };
}
