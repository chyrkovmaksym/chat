import type { ClientEnvelope, ServerEnvelope } from "@/entities/protocol";
import { getWsUrl } from "@/shared/config/urls";

export type ConnectionStatus =
  | "disconnected"
  | "connecting"
  | "connected"
  | "reconnecting";

export class WebSocketClient {
  private ws: WebSocket | null = null;
  private heartbeatTimer: ReturnType<typeof setInterval> | null = null;
  private reconnectTimer: ReturnType<typeof setTimeout> | null = null;
  private reconnectAttempt = 0;
  private intentionalClose = false;
  private accessToken: string | null = null;

  onEnvelope: ((envelope: ServerEnvelope) => void) | null = null;
  onStatusChange: ((status: ConnectionStatus) => void) | null = null;

  connect(accessToken: string) {
    this.accessToken = accessToken;
    this.intentionalClose = false;

    if (
      this.ws &&
      (this.ws.readyState === WebSocket.OPEN ||
        this.ws.readyState === WebSocket.CONNECTING)
    ) {
      return;
    }

    this.clearReconnectTimer();
    this.reconnectAttempt = 0;
    this.closeCurrentSocket();
    this.openSocket();
  }

  disconnect() {
    this.intentionalClose = true;
    this.clearTimers();
    this.closeCurrentSocket();
    this.accessToken = null;
    this.reconnectAttempt = 0;
    this.onStatusChange?.("disconnected");
  }

  send(action: string, payload: Record<string, unknown>, requestId?: string) {
    if (!this.ws || this.ws.readyState !== WebSocket.OPEN) return;
    const envelope: ClientEnvelope = {
      v: 2,
      action,
      payload,
      ...(requestId ? { requestId } : {}),
    };
    this.ws.send(JSON.stringify(envelope));
  }

  private openSocket() {
    if (!this.accessToken || this.intentionalClose) return;
    this.clearReconnectTimer();

    const status: ConnectionStatus =
      this.reconnectAttempt > 0 ? "reconnecting" : "connecting";
    this.onStatusChange?.(status);

    const url = `${getWsUrl()}?access_token=${encodeURIComponent(this.accessToken)}`;
    const ws = new WebSocket(url);

    ws.onopen = () => {
      if (this.ws !== ws) return;
      this.reconnectAttempt = 0;
      this.onStatusChange?.("connected");
      this.startHeartbeat();
    };

    ws.onmessage = (ev) => {
      if (this.ws !== ws) return;
      try {
        const envelope = JSON.parse(ev.data as string) as ServerEnvelope;
        if (envelope.v === 2) this.onEnvelope?.(envelope);
      } catch {
        /* ignore malformed */
      }
    };

    ws.onclose = () => {
      if (this.ws !== ws) return;
      this.stopHeartbeat();
      this.ws = null;
      if (!this.intentionalClose) {
        this.scheduleReconnect();
      } else {
        this.onStatusChange?.("disconnected");
      }
    };

    ws.onerror = () => {
      ws.close();
    };

    this.ws = ws;
  }

  private scheduleReconnect() {
    if (this.intentionalClose || !this.accessToken) return;
    this.onStatusChange?.("reconnecting");
    const delay = Math.min(1000 * 2 ** this.reconnectAttempt, 30000);
    this.reconnectAttempt++;
    this.reconnectTimer = setTimeout(() => {
      this.closeCurrentSocket();
      this.openSocket();
    }, delay);
  }

  private closeCurrentSocket() {
    const socket = this.ws;
    if (!socket) return;
    this.ws = null;
    this.stopHeartbeat();
    socket.onopen = null;
    socket.onmessage = null;
    socket.onclose = null;
    socket.onerror = null;
    if (
      socket.readyState === WebSocket.OPEN ||
      socket.readyState === WebSocket.CONNECTING
    ) {
      socket.close();
    }
  }

  private startHeartbeat() {
    this.stopHeartbeat();
    this.heartbeatTimer = setInterval(() => {
      this.send("ping", {});
    }, 25000);
  }

  private stopHeartbeat() {
    if (this.heartbeatTimer) {
      clearInterval(this.heartbeatTimer);
      this.heartbeatTimer = null;
    }
  }

  private clearReconnectTimer() {
    if (this.reconnectTimer) {
      clearTimeout(this.reconnectTimer);
      this.reconnectTimer = null;
    }
  }

  private clearTimers() {
    this.stopHeartbeat();
    this.clearReconnectTimer();
  }
}

export const wsClient = new WebSocketClient();
