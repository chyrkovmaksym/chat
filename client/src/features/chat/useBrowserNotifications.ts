import { useCallback } from 'react'
import {
  loadDesktopNotificationsEnabled,
  saveDesktopNotificationsEnabled,
} from '@/features/chat/notificationSettings'

export function useBrowserNotifications() {
  const permission =
    typeof Notification !== 'undefined' ? Notification.permission : 'denied'

  const requestPermission = useCallback(async () => {
    if (typeof Notification === 'undefined') return false
    const result = await Notification.requestPermission()
    if (result === 'granted') {
      saveDesktopNotificationsEnabled(true)
      return true
    }
    return false
  }, [])

  const setEnabled = useCallback((enabled: boolean) => {
    saveDesktopNotificationsEnabled(enabled)
  }, [])

  return {
    supported: typeof Notification !== 'undefined',
    permission,
    enabled: loadDesktopNotificationsEnabled(),
    requestPermission,
    setEnabled,
  }
}
