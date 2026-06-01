import { useState } from 'react'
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
            and restart <code className="text-xs">dotnet run</code>.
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
