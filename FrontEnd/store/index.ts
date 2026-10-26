"use client";

import {
  Action,
  configureStore,
  ThunkAction,
} from "@reduxjs/toolkit";
import {
  FLUSH,
  PAUSE,
  PERSIST,
  PURGE,
  REGISTER,
  REHYDRATE,
  persistReducer,
  persistStore,
} from "redux-persist";
import {
  TypedUseSelectorHook,
  useDispatch,
  useSelector,
} from "react-redux";

import { apiService } from "@services/apiService";
import authReducer from "@store/authSlice";

const createNoopStorage = () => ({
  getItem(_key: string) {
    return Promise.resolve(null);
  },
  setItem(_key: string, value: string) {
    return Promise.resolve(value);
  },
  removeItem(_key: string) {
    return Promise.resolve();
  },
});

const storage =
  typeof window !== "undefined"
    ? // eslint-disable-next-line @typescript-eslint/no-require-imports
      require("redux-persist/lib/storage").default
    : createNoopStorage();

const persistConfig = {
  key: "languageInstituteRoot",
  version: 1,
  storage,
  whitelist: ["user", "role", "isAuthenticated"],
};

// persistReducer expects a reducer; auth slice state keys match whitelist fields
const persistedAuth = persistReducer(
  { ...persistConfig, whitelist: undefined },
  authReducer
);

export const store = configureStore({
  reducer: {
    [apiService.reducerPath]: apiService.reducer,
    auth: persistedAuth,
  },
  middleware: (getDefaultMiddleware) =>
    getDefaultMiddleware({
      serializableCheck: {
        ignoredActions: [FLUSH, REHYDRATE, PAUSE, PERSIST, PURGE, REGISTER],
      },
    }).concat(apiService.middleware),
});

/**
 * The state the server renders with: nobody is signed in there. ReduxProvider hands it to react-redux as
 * serverState, so the hydration render matches the server HTML even when the saved session was restored first.
 */
export const serverState = store.getState();

// Only the browser has a saved session to restore; on the server the store stays signed out.
export const persistor = typeof window !== "undefined" ? persistStore(store) : null;

export type RootState = ReturnType<typeof store.getState>;
export type AppDispatch = typeof store.dispatch;
export type AppThunk<ReturnType = void> = ThunkAction<
  ReturnType,
  RootState,
  unknown,
  Action<string>
>;

export const useAppDispatch = () => useDispatch<AppDispatch>();
export const useAppSelector: TypedUseSelectorHook<RootState> = useSelector;
