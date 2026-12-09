"use client";

import type { HubConnection } from "@microsoft/signalr";
import { useCallback, useEffect, useRef, useState } from "react";

import type { RoomState } from "@hooks/useClassroomHub";
import type { SessionAgenda, SessionGrammar, SessionVocabulary } from "@models/redesign";
import { useGetData } from "@services/apiService";

export type ReactionKind = "got" | "repeat" | "slower" | "question" | "bravo";
export type Reaction = { id: string; userId: number; fullName: string; kind: ReactionKind; at: number };
export type Caption = { userId: number; fullName: string; text: string; isFinal: boolean; at: number };
export type Poll = {
  id: number;
  question: string;
  options: string[];
  anonymous: boolean;
  open: boolean;
  revealed: boolean;
  totalVotes: number;
  counts: number[] | null;
  voterIds: number[][] | null;
  myVote: number | null;
  startedAt: string;
};
export type ClassTimer = { endsAtUtc: string; durationSeconds: number; label?: string | null };
export type Breakout = {
  active: boolean;
  groupCount: number;
  endsAtUtc?: string | null;
  task?: string | null;
  words: string[];
  helpGroups: number[];
  teacherFocusGroup?: number | null;
  /** Teacher is talking to every group at once (from the overview). */
  teacherBroadcast?: boolean;
  lastMessage?: { text: string; at: string; fromUserId: number } | null;
  groups: Array<{ group: number; userIds: number[] }>;
};

type ToolsState = {
  agenda?: SessionAgenda | null;
  poll?: Poll | null;
  timer?: ClassTimer | null;
  spotlightUserId?: number | null;
  screenShareUserId?: number | null;
  talkSeconds?: Record<string, number> | null;
};

/**
 * Teaching tools on top of the classroom hub connection (see Api/Hubs/ClassroomHub.Tools.cs).
 * Joiners get the current state through RoomState.tools; live changes arrive as events.
 */
export function useClassroomTools({
  sessionId,
  connection,
  invoke,
  roomState,
}: {
  sessionId: string;
  connection: HubConnection | null;
  invoke: (method: string, ...args: unknown[]) => Promise<void>;
  roomState: RoomState | null;
}) {
  const [agenda, setAgenda] = useState<SessionAgenda | null>(null);
  const [reactions, setReactions] = useState<Reaction[]>([]);
  const [talkSeconds, setTalkSeconds] = useState<Record<number, number>>({});
  const [words, setWords] = useState<SessionVocabulary[]>([]);
  const [grammar, setGrammar] = useState<SessionGrammar[]>([]);
  const [caption, setCaption] = useState<Caption | null>(null);
  const [breakout, setBreakout] = useState<Breakout | null>(null);
  const [poll, setPoll] = useState<Poll | null>(null);
  const [timer, setTimer] = useState<ClassTimer | null>(null);
  const [spotlightUserId, setSpotlightUserId] = useState<number | null>(null);
  const [screenShareUserId, setScreenShareUserId] = useState<number | null>(null);
  const [autoSavedWordIds, setAutoSavedWordIds] = useState<Set<number>>(new Set());
  const [autoSavedGrammarIds, setAutoSavedGrammarIds] = useState<Set<number>>(new Set());
  const [sessionEnded, setSessionEnded] = useState(false);
  const selfIdRef = useRef(0);
  selfIdRef.current = roomState?.selfUserId ?? 0;

  // Pinned words so far (late joiners / reloads).
  const admitted = Boolean(roomState && !roomState.awaitingAdmission);
  const { data: vocabData, refetch: refetchWords } = useGetData<SessionVocabulary[]>({
    url: `LiveSessions/${sessionId}/vocabulary`,
    id: `vocab-${sessionId}`,
    skip: !admitted,
  });
  useEffect(() => {
    if (vocabData?.isSuccess && Array.isArray(vocabData.data)) setWords(vocabData.data);
  }, [vocabData]);
  const { data: grammarData } = useGetData<SessionGrammar[]>({
    url: `LiveSessions/${sessionId}/grammar`,
    id: `grammar-${sessionId}`,
    skip: !admitted,
  });
  useEffect(() => {
    if (grammarData?.isSuccess && Array.isArray(grammarData.data)) setGrammar(grammarData.data);
  }, [grammarData]);

  // Initial tool state from RoomState.
  const tools = (roomState as (RoomState & { tools?: ToolsState | null }) | null)?.tools;
  useEffect(() => {
    if (!tools) return;
    if (tools.agenda) setAgenda(tools.agenda);
    setPoll(tools.poll ?? null);
    setTimer(tools.timer ?? null);
    setSpotlightUserId(tools.spotlightUserId ?? null);
    setScreenShareUserId(tools.screenShareUserId ?? null);
    if (tools.talkSeconds) {
      const map: Record<number, number> = {};
      for (const [k, v] of Object.entries(tools.talkSeconds)) map[Number(k)] = Number(v) || 0;
      setTalkSeconds((prev) => ({ ...prev, ...map }));
    }
  }, [tools]);

  useEffect(() => {
    if (!roomState?.breakoutActive) setBreakout((b) => (b?.active ? { ...b, active: false } : b));
  }, [roomState?.breakoutActive]);

  useEffect(() => {
    if (!connection) return;
    const handlers: Array<[string, (...args: never[]) => void]> = [
      ["AgendaChanged", ((a: SessionAgenda) => setAgenda(a)) as never],
      [
        "Reaction",
        ((r: { userId: number; fullName: string; kind: ReactionKind; at: string }) => {
          const item: Reaction = { id: `${r.userId}-${Date.now()}-${Math.random()}`, userId: r.userId, fullName: r.fullName, kind: r.kind, at: Date.now() };
          setReactions((prev) => [...prev.filter((x) => Date.now() - x.at < 60_000), item].slice(-30));
        }) as never,
      ],
      ["TalkTimeUpdated", ((t: { userId: number; talkSeconds: number }) => setTalkSeconds((prev) => ({ ...prev, [t.userId]: t.talkSeconds }))) as never],
      [
        "WordPinned",
        ((p: { word: SessionVocabulary; autoSavedForUserIds: number[] }) => {
          const saved = (p.autoSavedForUserIds ?? []).includes(selfIdRef.current);
          setWords((prev) => (prev.some((w) => w.id === p.word.id) ? prev : [...prev, { ...p.word, savedByMe: saved }]));
          if (saved) setAutoSavedWordIds((prev) => new Set(prev).add(p.word.id));
        }) as never,
      ],
      ["WordUnpinned", ((p: { id: number }) => setWords((prev) => prev.filter((w) => w.id !== p.id))) as never],
      [
        "GrammarPinned",
        ((p: { grammar: SessionGrammar; autoSavedForUserIds: number[] }) => {
          const saved = (p.autoSavedForUserIds ?? []).includes(selfIdRef.current);
          setGrammar((prev) => (prev.some((g) => g.id === p.grammar.id) ? prev : [...prev, { ...p.grammar, savedByMe: saved }]));
          if (saved) setAutoSavedGrammarIds((prev) => new Set(prev).add(p.grammar.id));
        }) as never,
      ],
      ["GrammarUnpinned", ((p: { id: number }) => setGrammar((prev) => prev.filter((g) => g.id !== p.id))) as never],
      ["Caption", ((c: Omit<Caption, "at">) => setCaption({ ...c, at: Date.now() })) as never],
      ["BreakoutChanged", ((b: Breakout) => setBreakout(b?.active ? b : null)) as never],
      ["PollChanged", ((p: Poll | null) => setPoll(p)) as never],
      ["TimerChanged", ((t: ClassTimer | null) => setTimer(t)) as never],
      ["SpotlightChanged", ((p: { userId: number | null }) => setSpotlightUserId(p?.userId ?? null)) as never],
      ["ScreenShareChanged", ((p: { userId: number; active: boolean }) => setScreenShareUserId(p.active ? p.userId : null)) as never],
      ["SessionEnded", (() => setSessionEnded(true)) as never],
    ];
    for (const [name, fn] of handlers) connection.on(name, fn as (...args: unknown[]) => void);
    return () => {
      for (const [name, fn] of handlers) connection.off(name, fn as (...args: unknown[]) => void);
    };
  }, [connection]);

  // Old reactions fade out; captions clear after a pause.
  useEffect(() => {
    const t = window.setInterval(() => {
      setReactions((prev) => (prev.length && Date.now() - prev[0].at > 60_000 ? prev.filter((x) => Date.now() - x.at < 60_000) : prev));
      setCaption((c) => (c && Date.now() - c.at > 6000 ? null : c));
    }, 2000);
    return () => window.clearInterval(t);
  }, []);

  const markWordSaved = useCallback((ids: number[]) => {
    setWords((prev) => prev.map((w) => (ids.includes(w.id) ? { ...w, savedByMe: true } : w)));
  }, []);
  const markGrammarSaved = useCallback((ids: number[]) => {
    setGrammar((prev) => prev.map((g) => (ids.includes(g.id) ? { ...g, savedByMe: true } : g)));
  }, []);

  return {
    agenda,
    reactions,
    talkSeconds,
    words,
    autoSavedWordIds,
    grammar,
    autoSavedGrammarIds,
    caption,
    breakout,
    poll,
    timer,
    spotlightUserId,
    screenShareUserId,
    sessionEnded,
    refetchWords,
    markWordSaved,
    markGrammarSaved,
    setAgendaLocal: setAgenda,
    setAgendaStep: (index: number | null) => invoke("SetAgendaStep", index),
    sendReaction: (kind: ReactionKind) => invoke("SendReaction", kind),
    reportTalkTime: (seconds: number) => invoke("ReportTalkTime", seconds),
    pinWord: (w: { word: string; ipa?: string; partOfSpeech?: string; meaning?: string; example?: string; languageId: number }) =>
      invoke("PinWordInLanguage", w.word, w.ipa || null, w.partOfSpeech || null, w.meaning || null, w.example || null, w.languageId),
    /** Pin a word from the word list (found with the pin search) with its saved details. */
    pinBankWord: (vocabularyWordId: number) => invoke("PinBankWord", vocabularyWordId),
    unpinWord: (id: number) => invoke("UnpinWord", id),
    pinGrammar: (grammarLessonId: number) => invoke("PinGrammar", grammarLessonId),
    unpinGrammar: (id: number) => invoke("UnpinGrammar", id),
    sendCaption: (text: string, isFinal: boolean) => invoke("SendCaption", text, isFinal),
    startBreakoutGroups: (groupCount: number, minutes: number, task: string | null, words: string[]) =>
      invoke("StartBreakoutGroups", groupCount, minutes, task, words),
    endBreakout: () => invoke("EndBreakout"),
    extendBreakout: (minutes: number) => invoke("ExtendBreakout", minutes),
    broadcastToBreakouts: (message: string) => invoke("BroadcastToBreakouts", message),
    callTeacher: () => invoke("CallTeacher"),
    clearBreakoutHelp: (group: number) => invoke("ClearBreakoutHelp", group),
    setTeacherBreakoutFocus: (group: number | null) => invoke("SetTeacherBreakoutFocus", group),
    setTeacherBreakoutBroadcast: (on: boolean) => invoke("SetTeacherBreakoutBroadcast", on),
    startPoll: (question: string, options: string[], anonymous: boolean) => invoke("StartPoll", question, options, anonymous),
    votePoll: (option: number) => invoke("VotePoll", option),
    endPoll: (reveal: boolean) => invoke("EndPoll", reveal),
    clearPoll: () => invoke("ClearPoll"),
    startTimer: (seconds: number, label?: string) => invoke("StartTimer", seconds, label ?? null),
    stopTimer: () => invoke("StopTimer"),
    setSpotlight: (userId: number | null) => invoke("SetSpotlight", userId),
    setScreenShare: (active: boolean) => invoke("SetScreenShare", active),
  };
}

export type ClassroomTools = ReturnType<typeof useClassroomTools>;
