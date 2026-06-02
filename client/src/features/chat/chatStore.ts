import { create } from 'zustand'
import { toast } from 'sonner'
import type {
  AttachmentMeta,
  ChatMessagePayload,
  ConversationKey,
  GroupDirectoryEntry,
  GroupInfo,
  HistoryMessageDto,
  MessageContentType,
  ServerEnvelope,
  ServerEventPayload,
  UiMessage,
  UserDirectoryEntry,
} from '@/entities/protocol'
import {
  ATTACHMENT_PLACEHOLDER,
  groupKey,
  isLegacyGroupKey,
  isUuid,
  parseConversationKey,
  privateKey,
} from '@/entities/protocol'
import { getCurrentUserId, getCurrentUsername } from '@/features/auth/tokenStorage'
import { migrateLegacyConversationKeys } from '@/features/chat/migrateConversationKeys'
import {
  clearChatPersistence,
  loadCachedMessages,
  loadLastReadIds,
  loadRecentConversations,
  loadUnreadCounts,
  removeRecentConversation,
  saveCachedMessages,
  saveLastReadIds,
  saveRecentConversation,
  saveUnreadCounts,
} from '@/features/chat/persistence'
import { notifyIncomingMessage } from '@/features/chat/messageNotifications'
import {
  addOnlineUsername,
  mergeOnlineUsernames,
} from '@/features/chat/presence'
import { api, ApiError } from '@/shared/api/http'
import { wsClient, type ConnectionStatus } from '@/shared/ws/WebSocketClient'

const loadingKeys = new Set<ConversationKey>()
const loadedAt = new Map<ConversationKey, number>()
const pendingJoinKeys = new Set<ConversationKey>()
const suppressedLoadKeys = new Set<ConversationKey>()
const leavingGroupIds = new Set<string>()
const pendingLeaveRequests = new Map<string, string>()
let inboxSyncedForSession = false
let presenceRefreshTimer: ReturnType<typeof setInterval> | null = null
let syncDirectoryDebounce: ReturnType<typeof setTimeout> | null = null
const pendingDirectoryUsernames = new Set<string>()

const PRESENCE_REFRESH_MS = 45_000
const SYNC_DIRECTORY_DEBOUNCE_MS = 300
/** Hide peer-offline hint briefly after we reconnect and refresh presence. */
const PEER_OFFLINE_HINT_DEBOUNCE_MS = 2_500

let peerOfflineHintDebounceTimer: ReturnType<typeof setTimeout> | null = null

function clearPeerOfflineHintDebounce() {
  if (peerOfflineHintDebounceTimer) {
    clearTimeout(peerOfflineHintDebounceTimer)
    peerOfflineHintDebounceTimer = null
  }
}

function startPeerOfflineHintDebounce(
  set: (partial: Pick<ChatState, 'peerOfflineHintDebouncing'>) => void,
) {
  clearPeerOfflineHintDebounce()
  set({ peerOfflineHintDebouncing: true })
  peerOfflineHintDebounceTimer = setTimeout(() => {
    peerOfflineHintDebounceTimer = null
    set({ peerOfflineHintDebouncing: false })
  }, PEER_OFFLINE_HINT_DEBOUNCE_MS)
}

function startPresenceRefresh(listUsers: () => void) {
  stopPresenceRefresh()
  presenceRefreshTimer = setInterval(() => listUsers(), PRESENCE_REFRESH_MS)
}

function stopPresenceRefresh() {
  if (presenceRefreshTimer) {
    clearInterval(presenceRefreshTimer)
    presenceRefreshTimer = null
  }
}

function scheduleSyncDirectoryForOnlineUsers(
  usernames: string[],
  registerUser: (userId: string, username: string) => void,
  getDirectory: () => Record<string, UserDirectoryEntry>,
) {
  for (const name of usernames) {
    if (name) pendingDirectoryUsernames.add(name)
  }
  if (syncDirectoryDebounce) clearTimeout(syncDirectoryDebounce)
  syncDirectoryDebounce = setTimeout(() => {
    syncDirectoryDebounce = null
    const directory = getDirectory()
    const toResolve = [...pendingDirectoryUsernames].filter(
      (name) =>
        !Object.values(directory).some(
          (e) => e.username.toLowerCase() === name.toLowerCase(),
        ),
    )
    pendingDirectoryUsernames.clear()
    if (toResolve.length === 0) return
    void api.resolveUsers(toResolve).then((res) => {
      for (const u of res.users) {
        registerUser(u.id, u.username)
      }
    })
  }, SYNC_DIRECTORY_DEBOUNCE_MS)
}

function suppressLoadKey(key: ConversationKey) {
  suppressedLoadKeys.add(key)
}

function shouldSuppressHistoryLoad(
  key: ConversationKey,
  status: number,
  groups: GroupInfo[],
): boolean {
  if (status !== 403 && status !== 404) return false
  if (suppressedLoadKeys.has(key)) return true
  if (isLegacyGroupKey(key)) return true
  const parsed = parseConversationKey(key)
  if (parsed?.type === 'group') {
    if (!isUuid(parsed.groupId)) return true
    const gid = parsed.groupId.toLowerCase()
    if (!groups.some((g) => g.id.toLowerCase() === gid)) return true
  }
  return false
}

function parseGroupsFromEvent(data: Record<string, unknown>): GroupInfo[] {
  const raw = data.groups
  if (!Array.isArray(raw)) return []
  return raw
    .map((item) => {
      const o = item as { id?: string; name?: string; isOwner?: boolean }
      if (!o.name || !o.id) return null
      return { id: o.id, name: o.name, isOwner: !!o.isOwner }
    })
    .filter((g): g is GroupInfo => g !== null)
}

function upsertGroup(groups: GroupInfo[], entry: GroupInfo): GroupInfo[] {
  const rest = groups.filter((g) => g.id !== entry.id)
  return [...rest, entry].sort((a, b) => a.name.localeCompare(b.name))
}

function isLeavingGroupId(groupId: string | undefined): boolean {
  if (!groupId) return false
  return leavingGroupIds.has(groupId.toLowerCase())
}

function cancelLeaveGroup(groupId: string, requestId?: string) {
  leavingGroupIds.delete(groupId.toLowerCase())
  if (requestId) pendingLeaveRequests.delete(requestId)
}

interface ChatState {
  connectionStatus: ConnectionStatus
  /** True after users.list since the current WS session; avoids offline hint on stale/empty presence. */
  presenceSynced: boolean
  /** True for a short period after reconnect before showing peer-offline hint. */
  peerOfflineHintDebouncing: boolean
  onlineUsers: string[]
  groups: GroupInfo[]
  userDirectory: Record<string, UserDirectoryEntry>
  groupDirectory: Record<string, GroupDirectoryEntry>
  activeConversation: ConversationKey | null
  messagesByKey: Record<ConversationKey, UiMessage[]>
  unreadByKey: Record<ConversationKey, number>
  pendingAttachments: AttachmentMeta[]
  loadingConversation: ConversationKey | null

  setConnectionStatus: (status: ConnectionStatus) => void
  connect: (accessToken: string) => void
  disconnectWs: () => void
  logoutReset: () => void
  handleEnvelope: (envelope: ServerEnvelope) => void
  activateConversation: (key: ConversationKey | null) => void
  loadConversation: (
    key: ConversationKey,
    options?: { silent?: boolean },
  ) => Promise<void>
  syncInbox: () => Promise<void>
  registerUser: (userId: string, username: string) => void
  registerGroup: (groupId: string, name: string) => void
  resolvePrivateKey: (username: string) => Promise<ConversationKey | null>
  sendPrivate: (
    targetUserId: string,
    message: string,
    contentType: MessageContentType,
    attachmentIds: string[],
  ) => void
  sendGroup: (
    groupId: string,
    message: string,
    contentType: MessageContentType,
    attachmentIds: string[],
  ) => void
  createGroup: (name: string) => Promise<ConversationKey>
  addGroupMember: (groupId: string, username: string) => Promise<void>
  deleteGroup: (groupId: string) => Promise<void>
  deletePrivateConversation: (peerUserId: string) => Promise<void>
  removeConversationLocal: (key: ConversationKey) => void
  leaveGroup: (groupId: string) => void
  editMessage: (
    messageId: string,
    text: string,
    contentType: MessageContentType,
  ) => void
  deleteMessage: (messageId: string) => void
  fetchGroupMembers: (groupId: string) => Promise<string[]>
  listUsers: () => void
  listGroups: () => void
  getUnread: (key: ConversationKey) => number
  getTotalUnread: () => number
  addPendingAttachment: (meta: AttachmentMeta) => void
  removePendingAttachment: (fileId: string) => void
  clearPendingAttachments: () => void
}

function payloadToUi(
  p: ChatMessagePayload,
  outgoing = false,
  status?: UiMessage['status'],
  requestId?: string,
): UiMessage {
  const isSystem = p.kind === 'system'
  return {
    id: p.messageId,
    messageId: p.messageId,
    kind: p.kind,
    from: p.from ?? '',
    text: p.text,
    contentType: p.contentType ?? 'text/plain',
    attachments: p.attachments ?? [],
    sentAt: p.sentAt,
    editedAt: p.editedAt,
    outgoing: isSystem ? false : outgoing,
    status,
    requestId,
  }
}

function applyHistoryDirectory(
  dto: HistoryMessageDto,
  registerUser: (userId: string, username: string) => void,
  registerGroup: (groupId: string, name: string) => void,
) {
  if (dto.fromId && dto.from) registerUser(dto.fromId, dto.from)
  if (dto.toId && dto.to) registerUser(dto.toId, dto.to)
  if (dto.groupId && dto.group) registerGroup(dto.groupId, dto.group)
}

function historyToUi(dto: HistoryMessageDto): UiMessage {
  const me = getCurrentUsername()
  const isSystem = dto.kind === 'system'
  return {
    id: dto.messageId,
    messageId: dto.messageId,
    kind: dto.kind,
    from: dto.from,
    text: dto.text,
    contentType: dto.contentType ?? 'text/plain',
    attachments: dto.attachments ?? [],
    sentAt: dto.sentAt,
    editedAt: dto.editedAt,
    outgoing: isSystem ? false : !!(me && dto.from === me),
  }
}

function normalizeText(text: string): string {
  const t = text.trim()
  return t === ATTACHMENT_PLACEHOLDER ? '' : t
}

function stripOptimisticDuplicates(
  existing: UiMessage[],
  incoming: UiMessage[],
): UiMessage[] {
  return existing.filter((ex) => {
    if (ex.messageId) return true
    if (!ex.outgoing || !ex.requestId) return true
    return !incoming.some((inc) => {
      if (inc.from !== ex.from) return false
      if (normalizeText(inc.text) !== normalizeText(ex.text)) return false
      const dt = Math.abs(
        new Date(inc.sentAt).getTime() - new Date(ex.sentAt).getTime(),
      )
      return dt < 5000
    })
  })
}

function dedupeMessageList(list: UiMessage[]): UiMessage[] {
  const map = new Map<string, UiMessage>()
  for (const m of list) {
    const key = m.messageId ?? (m.requestId ? `req:${m.requestId}` : m.id)
    map.set(key, m)
  }
  const result = [...map.values()]
  for (const m of result) {
    if (!m.messageId) continue
    for (const [k, v] of map) {
      if (!k.startsWith('req:')) continue
      if (v.requestId && normalizeText(v.text) === normalizeText(m.text)) {
        map.delete(k)
      }
    }
  }
  return [...map.values()].sort(
    (a, b) => new Date(a.sentAt).getTime() - new Date(b.sentAt).getTime(),
  )
}

function mergeMessages(
  existing: UiMessage[],
  incoming: UiMessage[],
): UiMessage[] {
  const cleaned = stripOptimisticDuplicates(existing, incoming)
  const map = new Map<string, UiMessage>()
  for (const m of cleaned) {
    const key = m.messageId ?? (m.requestId ? `req:${m.requestId}` : m.id)
    map.set(key, m)
  }
  for (const m of incoming) {
    const key = m.messageId ?? m.id
    map.set(key, m)
  }
  return dedupeMessageList([...map.values()])
}

function conversationKeyFromPayload(
  p: ChatMessagePayload,
  registerUser: (userId: string, username: string) => void,
  registerGroup: (groupId: string, name: string) => void,
): ConversationKey | null {
  const me = getCurrentUsername()
  const meId = getCurrentUserId()
  if (p.fromId && p.from) registerUser(p.fromId, p.from)
  if (p.kind === 'system' && p.groupId) {
    if (p.group) registerGroup(p.groupId, p.group)
    return groupKey(p.groupId)
  }
  if (p.kind === 'private') {
    if (p.toId && p.to) registerUser(p.toId, p.to)
    if (p.fromId && meId) {
      const peerId = p.fromId === meId ? p.toId : p.fromId
      if (peerId) return privateKey(peerId)
    }
    if (!me) return null
    const other = p.from === me ? p.to : p.from
    if (!other) return null
    return privateKey(other)
  }
  if (p.groupId) {
    if (p.group) registerGroup(p.groupId, p.group)
    return groupKey(p.groupId)
  }
  if (p.group) return groupKey(p.group)
  return null
}

function conversationKeyFromDeleted(
  data: Record<string, unknown>,
  registerUser: (userId: string, username: string) => void,
  registerGroup: (groupId: string, name: string) => void,
): ConversationKey | null {
  const kind = data.kind as string | undefined
  if (kind === 'group') {
    const groupId = data.groupId as string | undefined
    const group = data.group as string | undefined
    if (groupId && group) registerGroup(groupId, group)
    if (groupId) return groupKey(groupId)
    if (group) return groupKey(group)
    return null
  }
  if (kind !== 'private') return null

  const fromId = data.fromId as string | undefined
  const from = data.from as string | undefined
  const toId = data.toId as string | undefined
  const to = data.to as string | undefined
  if (fromId && from) registerUser(fromId, from)
  if (toId && to) registerUser(toId, to)

  const meId = getCurrentUserId()
  if (meId && fromId) {
    const peerId = fromId === meId ? toId : fromId
    if (peerId) return privateKey(peerId)
  }
  const me = getCurrentUsername()
  if (!me) return null
  const other = from === me ? to : from
  if (!other) return null
  return privateKey(other)
}

function filterMessagesForPersist(
  messagesByKey: Record<ConversationKey, UiMessage[]>,
): Record<ConversationKey, UiMessage[]> {
  const out: Record<ConversationKey, UiMessage[]> = {}
  for (const [k, list] of Object.entries(messagesByKey)) {
    out[k] = list.filter(
      (m) => m.messageId || (m.outgoing && m.status === 'sending'),
    )
  }
  return out
}

function persistState(state: ChatState) {
  saveCachedMessages(filterMessagesForPersist(state.messagesByKey))
  saveUnreadCounts(state.unreadByKey)
}

function markConversationRead(
  key: ConversationKey,
  messages: UiMessage[],
  unreadByKey: Record<ConversationKey, number>,
  lastRead: Record<ConversationKey, string>,
) {
  const list = messages
  const last = list[list.length - 1]
  if (last?.messageId) lastRead[key] = last.messageId
  unreadByKey[key] = 0
}

export const useChatStore = create<ChatState>((set, get) => ({
  connectionStatus: 'disconnected',
  presenceSynced: false,
  peerOfflineHintDebouncing: true,
  onlineUsers: [],
  groups: [],
  userDirectory: {},
  groupDirectory: {},
  activeConversation: null,
  messagesByKey: loadCachedMessages(),
  unreadByKey: loadUnreadCounts(),
  pendingAttachments: [],
  loadingConversation: null,

  setConnectionStatus: (status) => set({ connectionStatus: status }),

  connect: (accessToken) => {
    wsClient.onStatusChange = (status) => {
      get().setConnectionStatus(status)
      if (status === 'connected') {
        set({ presenceSynced: false })
        startPeerOfflineHintDebounce(set)
        get().listUsers()
        get().listGroups()
        startPresenceRefresh(() => get().listUsers())
      } else if (status === 'disconnected') {
        clearPeerOfflineHintDebounce()
        set({ peerOfflineHintDebouncing: true })
        stopPresenceRefresh()
      }
    }
    wsClient.onEnvelope = (envelope) => get().handleEnvelope(envelope)
    wsClient.connect(accessToken)
  },

  disconnectWs: () => {
    wsClient.disconnect()
    inboxSyncedForSession = false
    stopPresenceRefresh()
    if (syncDirectoryDebounce) {
      clearTimeout(syncDirectoryDebounce)
      syncDirectoryDebounce = null
    }
    pendingDirectoryUsernames.clear()
    clearPeerOfflineHintDebounce()
    set({
      connectionStatus: 'disconnected',
      onlineUsers: [],
      presenceSynced: false,
      peerOfflineHintDebouncing: true,
    })
  },

  logoutReset: () => {
    wsClient.disconnect()
    inboxSyncedForSession = false
    clearPeerOfflineHintDebounce()
    stopPresenceRefresh()
    if (syncDirectoryDebounce) {
      clearTimeout(syncDirectoryDebounce)
      syncDirectoryDebounce = null
    }
    pendingDirectoryUsernames.clear()
    leavingGroupIds.clear()
    pendingLeaveRequests.clear()
    clearChatPersistence()
    set({
      connectionStatus: 'disconnected',
      presenceSynced: false,
      peerOfflineHintDebouncing: true,
      onlineUsers: [],
      groups: [],
      userDirectory: {},
      groupDirectory: {},
      activeConversation: null,
      messagesByKey: {},
      unreadByKey: {},
      pendingAttachments: [],
      loadingConversation: null,
    })
  },

  getUnread: (key) => get().unreadByKey[key] ?? 0,

  getTotalUnread: () =>
    Object.values(get().unreadByKey).reduce((a, b) => a + b, 0),

  registerUser: (userId, username) => {
    const id = userId.toLowerCase()
    set((s) => ({
      userDirectory: { ...s.userDirectory, [id]: { username } },
    }))
  },

  registerGroup: (groupId, name) => {
    const id = groupId.toLowerCase()
    set((s) => ({
      groupDirectory: { ...s.groupDirectory, [id]: { name } },
    }))
  },

  resolvePrivateKey: async (username) => {
    const cached = Object.entries(get().userDirectory).find(
      ([, e]) => e.username.toLowerCase() === username.toLowerCase(),
    )
    if (cached) return privateKey(cached[0])
    const res = await api.resolveUsers([username])
    const u = res.users[0]
    if (!u) return null
    get().registerUser(u.id, u.username)
    return privateKey(u.id)
  },

  handleEnvelope: (envelope) => {
    const { type, payload, requestId } = envelope

    if (type === 'error') {
      const message = (payload.message as string) ?? 'Error'
      if (requestId && pendingLeaveRequests.has(requestId)) {
        const groupId = pendingLeaveRequests.get(requestId)!
        cancelLeaveGroup(groupId, requestId)
        toast.error(message)
        return
      }
      toast.error(message)
      if (requestId) {
        set((s) => {
          const next = { ...s.messagesByKey }
          for (const k of Object.keys(next)) {
            next[k] = next[k].map((m) =>
              m.requestId === requestId ? { ...m, status: 'failed' } : m,
            )
          }
          const state = { ...s, messagesByKey: next }
          persistState(state as ChatState)
          return { messagesByKey: next }
        })
      }
      return
    }

    if (type === 'ack' && requestId) {
      if (pendingLeaveRequests.has(requestId)) {
        const groupId = pendingLeaveRequests.get(requestId)!
        pendingLeaveRequests.delete(requestId)
        finalizeLeaveGroup(groupId)
        return
      }
      set((s) => {
        const next = { ...s.messagesByKey }
        const ackMessageId = payload.messageId as string | undefined
        for (const k of Object.keys(next)) {
          next[k] = next[k].map((m) => {
            if (m.requestId !== requestId) return m
            if (ackMessageId) {
              return {
                ...m,
                messageId: ackMessageId,
                id: ackMessageId,
                status: 'sent' as const,
              }
            }
            return { ...m, status: 'sent' as const }
          })
          next[k] = dedupeMessageList(next[k])
        }
        const state = { ...s, messagesByKey: next }
        persistState(state as ChatState)
        return { messagesByKey: next }
      })
      return
    }

    if (type === 'event') {
      const ev = payload as unknown as ServerEventPayload
      const { name, data } = ev
      if (name === 'users.list') {
        const users = mergeOnlineUsernames((data.users as string[]) ?? [])
        const wasPresenceSynced = get().presenceSynced
        set({ onlineUsers: users, presenceSynced: true })
        if (!wasPresenceSynced) {
          startPeerOfflineHintDebounce(set)
        }
        scheduleSyncDirectoryForOnlineUsers(
          users,
          get().registerUser,
          () => get().userDirectory,
        )
        return
      }
      if (name === 'groups.list') {
        const groups = parseGroupsFromEvent(data)
        for (const g of groups) {
          get().registerGroup(g.id, g.name)
        }
        void migrateLegacyConversationKeys(groups).then((remap) => {
          if (remap.size > 0) {
            set((s) => ({
              messagesByKey: Object.fromEntries(
                Object.entries(s.messagesByKey).map(([k, v]) => [
                  remap.get(k) ?? k,
                  v,
                ]),
              ),
              unreadByKey: Object.fromEntries(
                Object.entries(s.unreadByKey).map(([k, v]) => [
                  remap.get(k) ?? k,
                  v,
                ]),
              ),
              activeConversation: s.activeConversation
                ? (remap.get(s.activeConversation) ?? s.activeConversation)
                : null,
            }))
          }
          if (!inboxSyncedForSession) {
            inboxSyncedForSession = true
            void get().syncInbox()
          }
        })
        set({ groups })
        for (const g of groups) saveRecentConversation(groupKey(g.id))
        return
      }
      if (name === 'user.online') {
        const username = data.username as string
        const userId = data.userId as string | undefined
        if (!username) return
        if (userId) get().registerUser(userId, username)
        set((s) => ({
          onlineUsers: addOnlineUsername(s.onlineUsers, username),
        }))
        scheduleSyncDirectoryForOnlineUsers(
          [username],
          get().registerUser,
          () => get().userDirectory,
        )
        return
      }
      if (name === 'user.offline') {
        const username = data.username as string
        if (!username) return
        const key = username.toLowerCase()
        set((s) => ({
          onlineUsers: s.onlineUsers.filter((u) => u.toLowerCase() !== key),
        }))
        return
      }
      if (name === 'group.joined' || name === 'group.created') {
        const group = data.group as string
        const groupId = (data.groupId as string) ?? ''
        const joinedUser = data.username as string
        const owner = data.owner as string | undefined
        if (!groupId) return
        get().registerGroup(groupId, group)
        const key = groupKey(groupId)
        saveRecentConversation(key)
        pendingJoinKeys.delete(key)
        const me = getCurrentUsername()
        const isOwner = !!(me && (joinedUser === me || owner === me))
        set((s) => ({
          groups: upsertGroup(s.groups, { id: groupId, name: group, isOwner }),
        }))
        if (me && joinedUser === me) {
          void get().loadConversation(key, { silent: true })
        }
        return
      }
      if (name === 'group.member_added') {
        const group = data.group as string
        const groupId = (data.groupId as string) ?? ''
        const added = data.username as string
        const me = getCurrentUsername()
        if (me && added === me && groupId) {
          get().registerGroup(groupId, group)
          const key = groupKey(groupId)
          saveRecentConversation(key)
          set((s) => ({
            groups: upsertGroup(s.groups, {
              id: groupId,
              name: group,
              isOwner: false,
            }),
          }))
          void get().loadConversation(key, { silent: true })
        }
        return
      }
      if (name === 'group.left') {
        const groupId = (data.groupId as string) ?? ''
        const leftUsername = data.username as string
        const me = getCurrentUsername()
        if (!me || leftUsername !== me || !groupId) return

        finalizeLeaveGroup(groupId)
        return
      }
      if (name === 'group.deleted') {
        const groupId = (data.groupId as string) ?? ''
        const group = data.group as string
        const key = groupId ? groupKey(groupId) : groupKey(group)
        suppressLoadKey(key)
        get().removeConversationLocal(key)
        set((s) => ({
          groups: groupId
            ? s.groups.filter((g) => g.id !== groupId)
            : s.groups.filter((g) => g.name !== group),
        }))
        return
      }
      if (name === 'message.deleted') {
        const key = conversationKeyFromDeleted(
          data,
          get().registerUser,
          get().registerGroup,
        )
        const messageId = data.messageId as string | undefined
        if (!key || !messageId) return

        set((s) => {
          const list = s.messagesByKey[key]
          if (!list?.some((m) => m.messageId === messageId)) return s
          const messagesByKey = {
            ...s.messagesByKey,
            [key]: list.filter((m) => m.messageId !== messageId),
          }
          const state = { ...s, messagesByKey }
          persistState(state as ChatState)
          return { messagesByKey }
        })
        return
      }
      if (name === 'conversation.deleted') {
        const kind = data.kind as string
        if (kind !== 'private') return
        const peerUserId = data.peerUserId as string | undefined
        const peer = data.peer as string | undefined
        if (peerUserId) {
          get().removeConversationLocal(privateKey(peerUserId))
        } else if (peer) {
          get().removeConversationLocal(privateKey(peer))
        }
        return
      }
      return
    }

    if (type === 'message') {
      const p = payload as unknown as ChatMessagePayload
      if (isLeavingGroupId(p.groupId)) return
      const key = conversationKeyFromPayload(
        p,
        get().registerUser,
        get().registerGroup,
      )
      if (!key) return

      const me = getCurrentUsername()
      const isSystem = p.kind === 'system'
      const ui = payloadToUi(p, !isSystem && p.from === me)
      saveRecentConversation(key)
      let isExistingMessage = false

      set((s) => {
        const list = s.messagesByKey[key] ?? []
        const existingIdx = list.findIndex((m) => m.messageId === p.messageId)
        if (existingIdx >= 0) {
          isExistingMessage = true
          const prev = list[existingIdx]
          const updated: UiMessage = {
            ...ui,
            outgoing: prev.outgoing,
            status: prev.status,
            requestId: prev.requestId,
          }
          const next = [...list]
          next[existingIdx] = updated
          const messagesByKey = { ...s.messagesByKey, [key]: next }
          const state = { ...s, messagesByKey }
          persistState(state as ChatState)
          return { messagesByKey }
        }

        const unreadByKey = { ...s.unreadByKey }
        if (
          !isSystem &&
          key !== s.activeConversation &&
          p.from &&
          p.from !== me
        ) {
          unreadByKey[key] = (unreadByKey[key] ?? 0) + 1
        }

        const messagesByKey = {
          ...s.messagesByKey,
          [key]: [...list, ui],
        }
        const state = { ...s, messagesByKey, unreadByKey }
        persistState(state as ChatState)
        return { messagesByKey, unreadByKey }
      })

      if (!isSystem && !isExistingMessage && p.from && p.from !== me) {
        notifyIncomingMessage(p, key, {
          isActiveConversation: key === get().activeConversation,
        })
      }

      if (
        p.kind === 'private' &&
        p.from !== me &&
        p.messageId &&
        !isExistingMessage
      ) {
        wsClient.send('message_ack', { messageId: p.messageId })
      }
    }
  },

  activateConversation: (key) => {
    set((s) => {
      if (!key) return { activeConversation: null }
      const unreadByKey = { ...s.unreadByKey }
      const lastRead = loadLastReadIds()
      markConversationRead(
        key,
        s.messagesByKey[key] ?? [],
        unreadByKey,
        lastRead,
      )
      saveLastReadIds(lastRead)
      saveRecentConversation(key)
      const state = { ...s, activeConversation: key, unreadByKey }
      persistState(state as ChatState)
      return { activeConversation: key, unreadByKey }
    })
    if (key) void get().loadConversation(key)
  },

  loadConversation: async (key, options) => {
    const parsed = parseConversationKey(key)
    if (!parsed) return
    if (parsed.type === 'group' && !isUuid(parsed.groupId)) return

    if (loadingKeys.has(key)) return
    const last = loadedAt.get(key)
    const hasMessages = (get().messagesByKey[key]?.length ?? 0) > 0
    if (hasMessages && last && Date.now() - last < 30_000) return

    loadingKeys.add(key)
    set({ loadingConversation: key })
    try {
      const res =
        parsed.type === 'private'
          ? await api.fetchPrivateHistory(parsed.userId)
          : await api.fetchGroupHistory(parsed.groupId)

      const incoming = res.messages.map((dto) => {
        applyHistoryDirectory(dto, get().registerUser, get().registerGroup)
        return historyToUi(dto)
      })
      pendingJoinKeys.delete(key)
      set((s) => {
        const messagesByKey = {
          ...s.messagesByKey,
          [key]: mergeMessages(s.messagesByKey[key] ?? [], incoming),
        }
        const state = { ...s, messagesByKey, loadingConversation: null }
        persistState(state as ChatState)
        return { messagesByKey, loadingConversation: null }
      })
    } catch (err) {
      const status = err instanceof ApiError ? err.status : 0
      const joinPending = pendingJoinKeys.has(key)
      if (joinPending && (status === 404 || status === 403)) {
        return
      }
      if (shouldSuppressHistoryLoad(key, status, get().groups)) {
        suppressedLoadKeys.delete(key)
        removeRecentConversation(key)
        get().removeConversationLocal(key)
        return
      }
      if (!options?.silent) {
        toast.error(err instanceof Error ? err.message : 'Failed to load history')
      }
    } finally {
      loadingKeys.delete(key)
      loadedAt.set(key, Date.now())
      if (get().loadingConversation === key) {
        set({ loadingConversation: null })
      }
    }
  },

  syncInbox: async () => {
    const keys = new Set<ConversationKey>(loadRecentConversations())
    for (const g of get().groups) keys.add(groupKey(g.id))

    await Promise.all(
      [...keys]
        .filter((k) => !loadingKeys.has(k))
        .map((k) => get().loadConversation(k, { silent: true })),
    )
  },

  sendPrivate: (targetUserId, message, contentType, attachmentIds) => {
    const me = getCurrentUsername()
    if (!me) return
    const requestId = crypto.randomUUID()
    const key = privateKey(targetUserId)
    saveRecentConversation(key)
    const optimistic: UiMessage = {
      id: requestId,
      kind: 'private',
      from: me,
      text: message,
      contentType,
      attachments: get().pendingAttachments,
      sentAt: new Date().toISOString(),
      outgoing: true,
      status: 'sending',
      requestId,
    }
    set((s) => {
      const messagesByKey = {
        ...s.messagesByKey,
        [key]: [...(s.messagesByKey[key] ?? []), optimistic],
      }
      const state = {
        ...s,
        messagesByKey,
        pendingAttachments: [],
      }
      persistState(state as ChatState)
      return {
        messagesByKey,
        pendingAttachments: [],
      }
    })
    wsClient.send(
      'private_message',
      {
        targetUserId,
        message,
        contentType,
        ...(attachmentIds.length ? { attachmentIds } : {}),
      },
      requestId,
    )
  },

  sendGroup: (groupId, message, contentType, attachmentIds) => {
    const me = getCurrentUsername()
    if (!me) return
    const requestId = crypto.randomUUID()
    const key = groupKey(groupId)
    saveRecentConversation(key)
    const optimistic: UiMessage = {
      id: requestId,
      kind: 'group',
      from: me,
      text: message,
      contentType,
      attachments: get().pendingAttachments,
      sentAt: new Date().toISOString(),
      outgoing: true,
      status: 'sending',
      requestId,
    }
    set((s) => {
      const messagesByKey = {
        ...s.messagesByKey,
        [key]: [...(s.messagesByKey[key] ?? []), optimistic],
      }
      const state = {
        ...s,
        messagesByKey,
        pendingAttachments: [],
      }
      persistState(state as ChatState)
      return {
        messagesByKey,
        pendingAttachments: [],
      }
    })
    wsClient.send(
      'group_message',
      {
        groupId,
        message,
        contentType,
        ...(attachmentIds.length ? { attachmentIds } : {}),
      },
      requestId,
    )
  },

  createGroup: async (name) => {
    const res = await api.createGroup(name)
    get().registerGroup(res.id, res.name)
    const key = groupKey(res.id)
    set((s) => ({
      groups: upsertGroup(s.groups, {
        id: res.id,
        name: res.name,
        isOwner: true,
      }),
    }))
    saveRecentConversation(key)
    get().listGroups()
    return key
  },

  addGroupMember: async (groupId, username) => {
    await api.addGroupMember(groupId, username)
    const name = get().groupDirectory[groupId.toLowerCase()]?.name ?? groupId
    toast.success(`Added ${username} to #${name}`)
  },

  deleteGroup: async (groupId) => {
    const name = get().groupDirectory[groupId.toLowerCase()]?.name ?? groupId
    const key = groupKey(groupId)
    suppressLoadKey(key)
    await api.deleteGroup(groupId)
    get().removeConversationLocal(key)
    set((s) => ({
      groups: s.groups.filter((g) => g.id !== groupId),
    }))
    toast.success(`Deleted group #${name}`)
  },

  deletePrivateConversation: async (peerUserId) => {
    await api.deletePrivateConversation(peerUserId)
    get().removeConversationLocal(privateKey(peerUserId))
    const label =
      get().userDirectory[peerUserId.toLowerCase()]?.username ?? peerUserId
    toast.success(`Deleted chat with ${label}`)
  },

  removeConversationLocal: (key) => {
    removeRecentConversation(key)
    loadingKeys.delete(key)
    loadedAt.delete(key)
    set((s) => {
      const messagesByKey = { ...s.messagesByKey }
      delete messagesByKey[key]
      const unreadByKey = { ...s.unreadByKey }
      delete unreadByKey[key]
      const activeConversation =
        s.activeConversation === key ? null : s.activeConversation
      const state = {
        ...s,
        messagesByKey,
        unreadByKey,
        activeConversation,
      }
      persistState(state as ChatState)
      saveUnreadCounts(unreadByKey)
      return {
        messagesByKey,
        unreadByKey,
        activeConversation,
      }
    })
  },

  editMessage: (messageId, text, contentType) => {
    wsClient.send('edit_message', { messageId, message: text, contentType })
  },

  deleteMessage: (messageId) => {
    wsClient.send('delete_message', { messageId })
  },

  leaveGroup: (groupId) => {
    const gid = groupId.toLowerCase()
    if (leavingGroupIds.has(gid)) return
    leavingGroupIds.add(gid)
    const requestId = crypto.randomUUID()
    pendingLeaveRequests.set(requestId, groupId)
    const name = get().groupDirectory[gid]?.name
    wsClient.send(
      'leave_group',
      {
        groupId,
        ...(name ? { group: name } : {}),
      },
      requestId,
    )
  },

  fetchGroupMembers: (groupId) =>
    api.listGroupMembers(groupId).then((r) => r.members),

  listUsers: () => wsClient.send('list_users', {}),
  listGroups: () => wsClient.send('list_groups', {}),

  addPendingAttachment: (meta) =>
    set((s) => ({ pendingAttachments: [...s.pendingAttachments, meta] })),

  removePendingAttachment: (fileId) =>
    set((s) => ({
      pendingAttachments: s.pendingAttachments.filter((a) => a.fileId !== fileId),
    })),

  clearPendingAttachments: () => set({ pendingAttachments: [] }),
}))

function finalizeLeaveGroup(groupId: string) {
  const gid = groupId.toLowerCase()
  leavingGroupIds.delete(gid)
  for (const [reqId, pendingId] of pendingLeaveRequests) {
    if (pendingId.toLowerCase() === gid) pendingLeaveRequests.delete(reqId)
  }
  const key = groupKey(groupId)
  suppressLoadKey(key)
  useChatStore.getState().removeConversationLocal(key)
  useChatStore.setState((s) => ({
    groups: s.groups.filter((g) => g.id.toLowerCase() !== gid),
  }))
}
