import { useEffect, useState } from 'react'
import type { AuditEventDto } from '@/entities/protocol'
import { api, ApiError } from '@/shared/api/http'
import { Link, useLocation } from 'react-router-dom'
import {
  loadDesktopNotificationsEnabled,
  loadNotificationSoundEnabled,
  saveDesktopNotificationsEnabled,
  saveNotificationSoundEnabled,
} from '@/features/chat/notificationSettings'
import { useBrowserNotifications } from '@/features/chat/useBrowserNotifications'
import { getPostLoginPath } from '@/app/router'
import {
  clearServerUrlOverrides,
  getApiUrl,
  getDefaultApiUrl,
  getDefaultWsUrl,
  getWsUrl,
  setServerUrls,
} from '@/shared/config/urls'
import { Button } from '@/shared/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card'
import { Input } from '@/shared/ui/input'

export function SettingsPage() {
  const location = useLocation()
  const chatBackPath =
    location.state && typeof location.state === 'object' && 'from' in location.state
      ? String((location.state as { from: string }).from)
      : getPostLoginPath()

  const [apiUrl, setApiUrl] = useState(getApiUrl())
  const [wsUrl, setWsUrl] = useState(getWsUrl())
  const [saved, setSaved] = useState(false)
  const [soundEnabled, setSoundEnabled] = useState(loadNotificationSoundEnabled)
  const [desktopEnabled, setDesktopEnabled] = useState(
    loadDesktopNotificationsEnabled,
  )
  const browserNotif = useBrowserNotifications()
  const [auditEvents, setAuditEvents] = useState<AuditEventDto[]>([])
  const [auditLoading, setAuditLoading] = useState(true)
  const [auditError, setAuditError] = useState<string | null>(null)

  useEffect(() => {
    let cancelled = false
    setAuditLoading(true)
    setAuditError(null)
    void api
      .fetchAuditEvents(30)
      .then((res) => {
        if (!cancelled) setAuditEvents(res.events)
      })
      .catch((err) => {
        if (!cancelled) {
          setAuditError(
            err instanceof ApiError ? err.message : 'Failed to load audit log',
          )
        }
      })
      .finally(() => {
        if (!cancelled) setAuditLoading(false)
      })
    return () => {
      cancelled = true
    }
  }, [])

  const handleSave = (e: React.FormEvent) => {
    e.preventDefault()
    setServerUrls(apiUrl.trim(), wsUrl.trim())
    setSaved(true)
    setTimeout(() => setSaved(false), 3000)
  }

  const handleReset = () => {
    clearServerUrlOverrides()
    setApiUrl(getDefaultApiUrl())
    setWsUrl(getDefaultWsUrl())
  }

  return (
    <div className="mx-auto max-w-lg p-6">
      <Card>
        <CardHeader>
          <CardTitle>Server URLs</CardTitle>
          <p className="text-sm text-[var(--color-muted-foreground)]">
            For LAN testing use your machine IP (e.g.{' '}
            <code className="text-xs">http://192.168.1.10:5050</code>). Add the
            Vite origin to server <code className="text-xs">Cors:AllowedOrigins</code>{' '}
            and restart the API (<code className="text-xs">dotnet run --project server/...</code>).
          </p>
        </CardHeader>
        <CardContent>
          <form onSubmit={handleSave} className="space-y-4">
            <div>
              <label className="mb-1 block text-sm font-medium">API URL</label>
              <Input
                value={apiUrl}
                onChange={(e) => setApiUrl(e.target.value)}
                placeholder="http://localhost:5050"
              />
            </div>
            <div>
              <label className="mb-1 block text-sm font-medium">WebSocket URL</label>
              <Input
                value={wsUrl}
                onChange={(e) => setWsUrl(e.target.value)}
                placeholder="ws://localhost:5050/ws"
              />
            </div>
            <div className="flex gap-2">
              <Button type="submit">Save (reload page after)</Button>
              <Button type="button" variant="outline" onClick={handleReset}>
                Reset to .env
              </Button>
            </div>
            {saved && (
              <p className="text-sm text-emerald-600">
                Saved. Reload the app to reconnect with new URLs.
              </p>
            )}
          </form>
          <div className="mt-8 border-t border-[var(--color-border)] pt-6">
            <h3 className="mb-3 text-sm font-medium">Notifications</h3>
            <label className="mb-3 flex items-center gap-2 text-sm">
              <input
                type="checkbox"
                checked={soundEnabled}
                onChange={(e) => {
                  setSoundEnabled(e.target.checked)
                  saveNotificationSoundEnabled(e.target.checked)
                }}
              />
              Play sound on new messages
            </label>
            {browserNotif.supported ? (
              <label className="flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={desktopEnabled}
                  onChange={async (e) => {
                    const on = e.target.checked
                    if (on && Notification.permission !== 'granted') {
                      const ok = await browserNotif.requestPermission()
                      if (!ok) return
                    }
                    setDesktopEnabled(on)
                    browserNotif.setEnabled(on)
                    saveDesktopNotificationsEnabled(on)
                  }}
                />
                Desktop notifications (when tab is in background)
              </label>
            ) : (
              <p className="text-xs text-[var(--color-muted-foreground)]">
                Desktop notifications are not supported in this browser.
              </p>
            )}
          </div>
          <div className="mt-8 border-t border-[var(--color-border)] pt-6">
            <h3 className="mb-2 text-sm font-medium">Recent server events</h3>
            <p className="mb-3 text-xs text-[var(--color-muted-foreground)]">
              Append-only audit log (delivery, connect, groups). Course demo: all
              authenticated users see recent system events.
            </p>
            {auditLoading && (
              <p className="text-sm text-[var(--color-muted-foreground)]">
                Loading…
              </p>
            )}
            {auditError && (
              <p className="text-sm text-red-600">{auditError}</p>
            )}
            {!auditLoading && !auditError && auditEvents.length === 0 && (
              <p className="text-sm text-[var(--color-muted-foreground)]">
                No events yet.
              </p>
            )}
            <ul className="max-h-64 space-y-2 overflow-y-auto text-xs">
              {auditEvents.map((ev) => (
                <li
                  key={ev.id}
                  className="rounded border border-[var(--color-border)] bg-[var(--color-muted)]/30 p-2"
                >
                  <div className="flex flex-wrap items-baseline justify-between gap-1">
                    <span className="font-mono font-medium">{ev.type}</span>
                    <time className="text-[var(--color-muted-foreground)]">
                      {new Date(ev.createdAt).toLocaleString()}
                    </time>
                  </div>
                  {ev.username && (
                    <div className="mt-0.5 text-[var(--color-muted-foreground)]">
                      user: {ev.username}
                    </div>
                  )}
                  <pre className="mt-1 max-h-16 overflow-hidden text-ellipsis whitespace-pre-wrap break-all opacity-80">
                    {formatAuditPayload(ev.payload)}
                  </pre>
                </li>
              ))}
            </ul>
          </div>
          <div className="mt-6">
            <Link
              to={chatBackPath}
              className="text-sm text-[var(--color-primary)] underline"
            >
              Back to chat
            </Link>
          </div>
        </CardContent>
      </Card>
    </div>
  )
}

function formatAuditPayload(payload: unknown): string {
  if (payload === null || payload === undefined) return ''
  if (typeof payload === 'string') return payload
  try {
    const s = JSON.stringify(payload)
    return s.length > 200 ? `${s.slice(0, 200)}…` : s
  } catch {
    return String(payload)
  }
}
