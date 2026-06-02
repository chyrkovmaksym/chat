const ACCESS = 'chat.accessToken'
const REFRESH = 'chat.refreshToken'

export interface StoredSession {
  accessToken: string
  refreshToken: string
}

function migrateLegacyLocalStorage() {
  const legacyAccess = localStorage.getItem(ACCESS)
  const legacyRefresh = localStorage.getItem(REFRESH)
  if (!legacyAccess || !legacyRefresh) return

  if (!sessionStorage.getItem(ACCESS)) {
    sessionStorage.setItem(ACCESS, legacyAccess)
    sessionStorage.setItem(REFRESH, legacyRefresh)
  }
  localStorage.removeItem(ACCESS)
  localStorage.removeItem(REFRESH)
}

migrateLegacyLocalStorage()

export function getTokens(): StoredSession | null {
  const accessToken = sessionStorage.getItem(ACCESS)
  const refreshToken = sessionStorage.getItem(REFRESH)
  if (!accessToken || !refreshToken) return null
  return { accessToken, refreshToken }
}

export function setTokens(tokens: StoredSession) {
  sessionStorage.setItem(ACCESS, tokens.accessToken)
  sessionStorage.setItem(REFRESH, tokens.refreshToken)
}

export function clearTokens() {
  sessionStorage.removeItem(ACCESS)
  sessionStorage.removeItem(REFRESH)
}

export function getAccessToken(): string | null {
  return sessionStorage.getItem(ACCESS)
}

export function decodeUsername(token: string): string | null {
  try {
    const payload = token.split('.')[1]
    if (!payload) return null
    const json = JSON.parse(atob(payload.replace(/-/g, '+').replace(/_/g, '/')))
    return (
      (json.unique_name as string) ??
      (json.preferred_username as string) ??
      (json.sub as string) ??
      null
    )
  } catch {
    return null
  }
}

export function decodeUserId(token: string): string | null {
  try {
    const payload = token.split('.')[1]
    if (!payload) return null
    const json = JSON.parse(atob(payload.replace(/-/g, '+').replace(/_/g, '/')))
    const sub = json.sub as string | undefined
    return sub && sub.length > 0 ? sub : null
  } catch {
    return null
  }
}

export function isAuthenticated(): boolean {
  return !!getAccessToken()
}
