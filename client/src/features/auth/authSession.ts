import {
  decodeUserId,
  decodeUsername,
  getTokens,
  type StoredSession,
} from '@/features/auth/tokenStorage'

export interface AuthSession {
  userId: string
  username: string
}

let session: AuthSession | null = null

function sessionFromTokens(tokens: StoredSession): AuthSession | null {
  const username = decodeUsername(tokens.accessToken)
  const userId = decodeUserId(tokens.accessToken)
  if (!username || !userId) return null
  return { userId, username }
}

export function hydrateSession(): AuthSession | null {
  const tokens = getTokens()
  if (!tokens) {
    session = null
    return null
  }
  session = sessionFromTokens(tokens)
  return session
}

export function setSessionFromTokens(tokens: StoredSession): AuthSession | null {
  session = sessionFromTokens(tokens)
  return session
}

export function clearSession() {
  session = null
}

export function getSession(): AuthSession | null {
  if (session) return session
  return hydrateSession()
}

export function getSessionUsername(): string | null {
  return getSession()?.username ?? null
}

export function getSessionUserId(): string | null {
  return getSession()?.userId ?? null
}

export function isSessionAuthenticated(): boolean {
  return !!getTokens() && !!getSession()
}

hydrateSession()
