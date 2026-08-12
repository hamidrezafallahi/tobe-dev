import { createApi } from "@reduxjs/toolkit/query/react";

import { customBaseQuery } from "@services/customBaseQuery";
import type { ApiResponse } from "@models/index";

export const apiService = createApi({
  reducerPath: "apiService",
  baseQuery: customBaseQuery,
  tagTypes: [
    "user",
    "class",
    "schedule",
    "grammar",
    "library",
    "session",
  ],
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
      providesTags: (result, error, { url, id }) => {
        const tag = url.split("/").filter(Boolean)[0]?.toLowerCase() || "unknown";
        return [{ type: tag as "user", id: id ?? "All" }];
      },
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
      invalidatesTags: (result, error, { url, id }) => {
        if (!result?.isSuccess) return [];
        const tag = url.split("/").filter(Boolean)[0]?.toLowerCase() || "unknown";
        return [{ type: tag as "user", id: id ?? "All" }];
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
      selectFromResult: (result) => ({
        ...result,
        data: result.data as ApiResponse<T> | undefined,
      }),
    }
  );

  return { data, ...rest };
}
