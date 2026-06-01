import type { ConversationKey, GroupInfo, UiMessage } from '@/entities/protocol'
import {
  groupKey,
  isLegacyGroupKey,
  isLegacyPrivateKey,
  normalizeGroupName,
  privateKey,
} from '@/entities/protocol'
import {
  loadCachedMessages,
  loadLastReadIds,
  loadRecentConversations,
  loadUnreadCounts,
  saveCachedMessages,
  saveLastReadIds,
  saveRecentConversations,
  saveUnreadCounts,
} from '@/features/chat/persistence'
import { api } from '@/shared/api/http'

function remapRecord<T>(
  record: Record<ConversationKey, T>,
  map: Map<ConversationKey, ConversationKey>,
): Record<ConversationKey, T> {
  const out: Record<ConversationKey, T> = {}
  for (const [oldKey, value] of Object.entries(record)) {
    const newKey = map.get(oldKey) ?? oldKey
    out[newKey] = value
  }
  return out
}

function buildGroupNameToId(groups: GroupInfo[]): Map<string, string> {
  const map = new Map<string, string>()
  for (const g of groups) {
    map.set(normalizeGroupName(g.name), g.id.toLowerCase())
  }
  return map
}

export async function migrateLegacyConversationKeys(
  groups: GroupInfo[],
): Promise<Map<ConversationKey, ConversationKey>> {
  const remap = new Map<ConversationKey, ConversationKey>()

  const keys = new Set<ConversationKey>([
    ...loadRecentConversations(),
    ...Object.keys(loadCachedMessages()),
    ...Object.keys(loadUnreadCounts()),
    ...Object.keys(loadLastReadIds()),
  ])

  const legacyPrivateUsernames = new Set<string>()
  for (const key of keys) {
    if (isLegacyPrivateKey(key)) {
      legacyPrivateUsernames.add(key.slice(8))
    }
  }

  const usernameToId = new Map<string, string>()
  if (legacyPrivateUsernames.size > 0) {
    const res = await api.resolveUsers([...legacyPrivateUsernames])
    for (const u of res.users) {
      usernameToId.set(u.username.toLowerCase(), u.id.toLowerCase())
    }
  }

  const groupNameToId = buildGroupNameToId(groups)

  for (const key of keys) {
    if (isLegacyPrivateKey(key)) {
      const username = key.slice(8)
      const id = usernameToId.get(username.toLowerCase())
      if (id) remap.set(key, privateKey(id))
      continue
    }
    if (isLegacyGroupKey(key)) {
      const name = key.slice(6)
      const id = groupNameToId.get(normalizeGroupName(name))
      if (id) remap.set(key, groupKey(id))
    }
  }

  if (remap.size === 0) return remap

  saveCachedMessages(
    remapRecord(loadCachedMessages(), remap) as Record<ConversationKey, UiMessage[]>,
  )
  saveUnreadCounts(remapRecord(loadUnreadCounts(), remap))
  saveLastReadIds(remapRecord(loadLastReadIds(), remap))

  const recent = loadRecentConversations()
    .map((k) => remap.get(k) ?? k)
    .filter((k, i, arr) => arr.indexOf(k) === i)
  saveRecentConversations(recent)

  return remap
}
