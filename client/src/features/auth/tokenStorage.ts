const ACCESS = 'chat.accessToken'
const REFRESH = 'chat.refreshToken'

export interface StoredSession {
  accessToken: string
  refreshToken: string
}

export function getTokens(): StoredSession | null {
  const accessToken = localStorage.getItem(ACCESS)
  const refreshToken = localStorage.getItem(REFRESH)
  if (!accessToken || !refreshToken) return null
  return { accessToken, refreshToken }
}

export function setTokens(tokens: StoredSession) {
  localStorage.setItem(ACCESS, tokens.accessToken)
  localStorage.setItem(REFRESH, tokens.refreshToken)
}

export function clearTokens() {
  localStorage.removeItem(ACCESS)
  localStorage.removeItem(REFRESH)
}

export function getAccessToken(): string | null {
  return localStorage.getItem(ACCESS)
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

export function getCurrentUsername(): string | null {
  const token = getAccessToken()
  if (!token) return null
  return decodeUsername(token)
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

export function getCurrentUserId(): string | null {
  const token = getAccessToken()
  if (!token) return null
  return decodeUserId(token)
}

export function isAuthenticated(): boolean {
  return !!getAccessToken()
}
