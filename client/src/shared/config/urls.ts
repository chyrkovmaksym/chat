const API_KEY = 'chat.apiUrl'
const WS_KEY = 'chat.wsUrl'

export function getApiUrl(): string {
  const stored = localStorage.getItem(API_KEY)
  if (stored) return stored.replace(/\/$/, '')
  return (import.meta.env.VITE_API_URL ?? 'http://localhost:5050').replace(
    /\/$/,
    '',
  )
}

export function getWsUrl(): string {
  const stored = localStorage.getItem(WS_KEY)
  if (stored) return stored.replace(/\/$/, '')
  return (import.meta.env.VITE_WS_URL ?? 'ws://localhost:5050/ws').replace(
    /\/$/,
    '',
  )
}

export function setServerUrls(apiUrl: string, wsUrl: string) {
  localStorage.setItem(API_KEY, apiUrl.replace(/\/$/, ''))
  localStorage.setItem(WS_KEY, wsUrl.replace(/\/$/, ''))
}

export function clearServerUrlOverrides() {
  localStorage.removeItem(API_KEY)
  localStorage.removeItem(WS_KEY)
}

export function getDefaultApiUrl(): string {
  return (import.meta.env.VITE_API_URL ?? 'http://localhost:5050').replace(
    /\/$/,
    '',
  )
}

export function getDefaultWsUrl(): string {
  return (import.meta.env.VITE_WS_URL ?? 'ws://localhost:5050/ws').replace(
    /\/$/,
    '',
  )
}
