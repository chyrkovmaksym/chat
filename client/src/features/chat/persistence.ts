import type { ConversationKey, UiMessage } from '@/entities/protocol'
import { decodeUsername, getAccessToken } from '@/features/auth/tokenStorage'

function scopeKey(suffix: string): string | null {
  const token = getAccessToken()
  if (!token) return null
  const user = decodeUsername(token) ?? 'anonymous'
  return `chat.${user}.${suffix}`
}

export function loadRecentConversations(): ConversationKey[] {
  const key = scopeKey('recent')
  if (!key) return []
  try {
    const raw = localStorage.getItem(key)
    if (!raw) return []
    return JSON.parse(raw) as ConversationKey[]
  } catch {
    return []
  }
}

export function saveRecentConversation(conversationKey: ConversationKey) {
  const key = scopeKey('recent')
  if (!key) return
  const list = loadRecentConversations().filter((k) => k !== conversationKey)
  list.unshift(conversationKey)
  localStorage.setItem(key, JSON.stringify(list.slice(0, 30)))
}

export function saveRecentConversations(conversationKeys: ConversationKey[]) {
  const storageKey = scopeKey('recent')
  if (!storageKey) return
  const unique = conversationKeys.filter((k, i, arr) => arr.indexOf(k) === i)
  localStorage.setItem(storageKey, JSON.stringify(unique.slice(0, 30)))
}

export function removeRecentConversation(conversationKey: ConversationKey) {
  saveRecentConversations(
    loadRecentConversations().filter((k) => k !== conversationKey),
  )
}

export function loadUnreadCounts(): Record<ConversationKey, number> {
  const key = scopeKey('unread')
  if (!key) return {}
  try {
    const raw = localStorage.getItem(key)
    if (!raw) return {}
    return JSON.parse(raw) as Record<ConversationKey, number>
  } catch {
    return {}
  }
}

export function saveUnreadCounts(counts: Record<ConversationKey, number>) {
  const key = scopeKey('unread')
  if (!key) return
  localStorage.setItem(key, JSON.stringify(counts))
}

export function loadLastReadIds(): Record<ConversationKey, string> {
  const key = scopeKey('lastRead')
  if (!key) return {}
  try {
    const raw = localStorage.getItem(key)
    if (!raw) return {}
    return JSON.parse(raw) as Record<ConversationKey, string>
  } catch {
    return {}
  }
}

export function saveLastReadIds(ids: Record<ConversationKey, string>) {
  const key = scopeKey('lastRead')
  if (!key) return
  localStorage.setItem(key, JSON.stringify(ids))
}

export function loadCachedMessages(): Record<ConversationKey, UiMessage[]> {
  const key = scopeKey('messages')
  if (!key) return {}
  try {
    const raw = localStorage.getItem(key)
    if (!raw) return {}
    return JSON.parse(raw) as Record<ConversationKey, UiMessage[]>
  } catch {
    return {}
  }
}

export function saveCachedMessages(messages: Record<ConversationKey, UiMessage[]>) {
  const key = scopeKey('messages')
  if (!key) return
  const trimmed: Record<ConversationKey, UiMessage[]> = {}
  for (const [k, list] of Object.entries(messages)) {
    trimmed[k] = list.slice(-200)
  }
  localStorage.setItem(key, JSON.stringify(trimmed))
}

export function saveLastPath(path: string) {
  const key = scopeKey('lastPath')
  if (!key) return
  localStorage.setItem(key, path)
}

export function loadLastPath(): string | null {
  const key = scopeKey('lastPath')
  if (!key) return null
  return localStorage.getItem(key)
}

export function clearChatPersistence() {
  const token = getAccessToken()
  if (!token) return
  const user = decodeUsername(token) ?? 'anonymous'
  const prefix = `chat.${user}.`
  for (let i = localStorage.length - 1; i >= 0; i--) {
    const k = localStorage.key(i)
    if (k?.startsWith(prefix)) localStorage.removeItem(k)
  }
}
