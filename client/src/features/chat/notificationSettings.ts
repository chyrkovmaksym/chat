const SOUND_KEY = 'chat.notificationSound'
const DESKTOP_KEY = 'chat.desktopNotifications'

export function loadNotificationSoundEnabled(): boolean {
  try {
    const v = localStorage.getItem(SOUND_KEY)
    return v === null ? true : v === 'true'
  } catch {
    return true
  }
}

export function saveNotificationSoundEnabled(enabled: boolean) {
  localStorage.setItem(SOUND_KEY, String(enabled))
}

export function loadDesktopNotificationsEnabled(): boolean {
  try {
    return localStorage.getItem(DESKTOP_KEY) === 'true'
  } catch {
    return false
  }
}

export function saveDesktopNotificationsEnabled(enabled: boolean) {
  localStorage.setItem(DESKTOP_KEY, String(enabled))
}
