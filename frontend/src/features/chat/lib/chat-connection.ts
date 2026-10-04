import {
  HubConnection,
  HubConnectionBuilder,
  LogLevel,
} from "@microsoft/signalr";
import { api, getInternalApiBaseUrl, InternalApiError } from "@/shared/lib/api";
import type {
  ChatPresenceEvent,
  ChatReactionsChanged,
  ChatRealtimeEvent,
  ChatTypingEvent,
  ChatUnreadChanged,
} from "@/shared/lib/api";
import {
  parseChatRealtimeEvent,
  parseChatTypingEvent,
  parseOnlinePeers,
  parsePresenceEvent,
  parseReactionsChanged,
  parseUnreadChanged,
} from "@/shared/lib/api/parsers/chat.parse";

export type ChatConnectionStatus =
  | "idle"
  | "connecting"
  | "connected"
  | "reconnecting"
  | "offline"
  | "unauthorized";

export interface ChatConnectionHandlers {
  onEvent: (event: ChatRealtimeEvent) => void;
  onTyping: (event: ChatTypingEvent) => void;
  onReaction: (event: ChatReactionsChanged) => void;
  /** My own "mark as unread" flag changed (on this or another of my devices). */
  onUnread: (event: ChatUnreadChanged) => void;
  /** A person who shares a chat with me came online or went offline. */
  onPresence: (event: ChatPresenceEvent) => void;
  /** Who among my chat partners is online right now (sent on every (re)connect and foreground). */
  onOnlinePeers: (employeeIds: string[]) => void;
  onStatus: (status: ChatConnectionStatus) => void;
  /**
   * Live delivery is best-effort, so whenever it may have been interrupted the app re-reads the authoritative state
   * over REST: after a reconnect, when the tab comes back to the foreground, and when the network returns.
   */
  onResync: (reason: "reconnected" | "foreground" | "online") => void;
}

const HUB_PATH = "/hubs/chat";
const MAX_BACKOFF_MS = 30_000;

const isAbort = (error: unknown) =>
  error instanceof DOMException && error.name === "AbortError";

/**
 * The SignalR connection to `/hubs/chat`.
 *
 * Auth: the browser sends the `identity_access` HttpOnly cookie (`withCredentials`), so no token is ever handled in JS.
 * The server closes every connection when that 15-minute token expires, so reconnection is done here (not with
 * SignalR's built-in policy): each attempt first makes an authenticated REST call, which transparently refreshes an
 * expired session (and sends the user to sign in if it cannot), and only then negotiates a new hub connection.
 */
export class ChatConnection {
  private hub: HubConnection | null = null;
  private stopped = true;
  private status: ChatConnectionStatus = "idle";
  private everConnected = false;
  private wake: (() => void) | null = null;
  private running = false;

  constructor(private readonly handlers: ChatConnectionHandlers) {}

  get currentStatus() {
    return this.status;
  }

  start() {
    if (!this.stopped) return;
    this.stopped = false;
    document.addEventListener("visibilitychange", this.onVisibility);
    window.addEventListener("online", this.onOnline);
    window.addEventListener("offline", this.onOffline);
    void this.connectLoop();
  }

  stop() {
    this.stopped = true;
    document.removeEventListener("visibilitychange", this.onVisibility);
    window.removeEventListener("online", this.onOnline);
    window.removeEventListener("offline", this.onOffline);
    this.wake?.();
    const hub = this.hub;
    this.hub = null;
    void hub?.stop().catch(() => undefined);
    this.setStatus("idle");
  }

  /** Fire-and-forget: a lost typing indicator is harmless and must never surface as an error. */
  setTyping(conversationId: string, isTyping: boolean) {
    if (this.status !== "connected" || !this.hub) return;
    this.hub.send("SetTyping", conversationId, isTyping).catch(() => undefined);
  }

  /** Asks the server who is online among my chat partners; a failure just leaves the last known answer. */
  private async refreshPresence() {
    const hub = this.hub;
    if (this.status !== "connected" || !hub) return;
    try {
      this.handlers.onOnlinePeers(
        parseOnlinePeers(await hub.invoke("GetOnlinePeers")),
      );
    } catch {
      /* presence is cosmetic; the next push or reconnect corrects it */
    }
  }

  private setStatus(status: ChatConnectionStatus) {
    if (this.status === status) return;
    this.status = status;
    this.handlers.onStatus(status);
  }

  private readonly onVisibility = () => {
    if (document.visibilityState !== "visible" || this.stopped) return;
    if (this.status === "connected") {
      // A hidden tab may have had its socket frozen or its events dropped.
      this.handlers.onResync("foreground");
      void this.refreshPresence();
    } else {
      this.wake?.();
      void this.connectLoop();
    }
  };

  private readonly onOnline = () => {
    if (this.stopped) return;
    this.wake?.();
    if (this.status === "connected") {
      this.handlers.onResync("online");
      void this.refreshPresence();
    } else void this.connectLoop();
  };

  private readonly onOffline = () => {
    if (!this.stopped) this.setStatus("offline");
  };

  private sleep(ms: number) {
    return new Promise<void>((resolve) => {
      const timer = window.setTimeout(resolve, ms);
      this.wake = () => {
        window.clearTimeout(timer);
        resolve();
      };
    }).finally(() => {
      this.wake = null;
    });
  }

  private async connectLoop() {
    if (this.running) return;
    this.running = true;
    let attempt = 0;
    try {
      while (!this.stopped && this.status !== "connected") {
        this.setStatus(this.everConnected ? "reconnecting" : "connecting");
        try {
          // An expired access cookie is renewed here; if it cannot be, the client redirects to sign in.
          await api.session.me();
          if (this.stopped) return;
          await this.openHub();
          attempt = 0;
          return;
        } catch (error) {
          if (isAbort(error) || this.stopped) return;
          if (error instanceof InternalApiError && error.status === 401) {
            this.setStatus("unauthorized");
            return;
          }
          this.setStatus(
            navigator.onLine === false
              ? "offline"
              : this.everConnected
                ? "reconnecting"
                : "connecting",
          );
          attempt += 1;
          const backoff = Math.min(
            MAX_BACKOFF_MS,
            1000 * 2 ** Math.min(attempt, 5),
          );
          await this.sleep(backoff / 2 + Math.random() * (backoff / 2));
        }
      }
    } finally {
      this.running = false;
    }
  }

  private async openHub() {
    const hub = new HubConnectionBuilder()
      .withUrl(`${getInternalApiBaseUrl()}${HUB_PATH}`, {
        withCredentials: true,
      })
      .configureLogging(LogLevel.Warning)
      .build();

    hub.on("chatEvent", (raw: unknown) => {
      try {
        this.handlers.onEvent(parseChatRealtimeEvent(raw));
      } catch {
        // An event this client cannot read is treated as "something changed": re-read the truth over REST.
        this.handlers.onResync("reconnected");
      }
    });
    hub.on("chatTyping", (raw: unknown) => {
      try {
        this.handlers.onTyping(parseChatTypingEvent(raw));
      } catch {
        /* ignore malformed typing pushes */
      }
    });
    hub.on("chatPresence", (raw: unknown) => {
      try {
        this.handlers.onPresence(parsePresenceEvent(raw));
      } catch {
        /* ignore malformed presence pushes */
      }
    });
    hub.on("chatReaction", (raw: unknown) => {
      try {
        this.handlers.onReaction(parseReactionsChanged(raw));
      } catch {
        /* a reaction push this client cannot read is healed by the next REST read */
      }
    });
    hub.on("chatUnread", (raw: unknown) => {
      try {
        this.handlers.onUnread(parseUnreadChanged(raw));
      } catch {
        /* the flag is part of the conversation list, so the next REST read heals a missed push */
      }
    });
    hub.onclose(() => {
      if (this.hub !== hub) return;
      this.hub = null;
      if (this.stopped) return;
      // Server closed us (token expiry) or the network dropped: reconnect with a fresh session.
      this.setStatus(navigator.onLine === false ? "offline" : "reconnecting");
      void this.connectLoop();
    });

    await hub.start();
    if (this.stopped) {
      await hub.stop().catch(() => undefined);
      return;
    }
    this.hub = hub;
    const reconnected = this.everConnected;
    this.everConnected = true;
    this.setStatus("connected");
    if (reconnected) this.handlers.onResync("reconnected");
    void this.refreshPresence();
  }
}
