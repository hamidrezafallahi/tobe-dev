import { createSlice, PayloadAction } from "@reduxjs/toolkit";

import type { AuthUser, UserRole } from "@models/index";

interface AuthState {
  user: AuthUser | null;
  role: UserRole | null;
  isAuthenticated: boolean;
}

const initialState: AuthState = {
  user: null,
  role: null,
  isAuthenticated: false,
};

const authSlice = createSlice({
  name: "auth",
  initialState,
  reducers: {
    setSession(
      state,
      action: PayloadAction<{ user?: AuthUser | null; role: UserRole }>
    ) {
      state.role = action.payload.role;
      state.user = action.payload.user ?? state.user;
      state.isAuthenticated = true;
    },
    setUser(state, action: PayloadAction<AuthUser | null>) {
      state.user = action.payload;
      if (action.payload) {
        state.role = action.payload.role;
        state.isAuthenticated = true;
      }
    },
    clearSession(state) {
      state.user = null;
      state.role = null;
      state.isAuthenticated = false;
    },
  },
});

export const { setSession, setUser, clearSession } = authSlice.actions;
export default authSlice.reducer;
