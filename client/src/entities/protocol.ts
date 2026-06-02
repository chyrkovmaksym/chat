export type MessageContentType = 'text/plain' | 'text/markdown'

export interface AttachmentMeta {
  fileId: string
  fileName: string
  mimeType: string
  size: number
  url: string
}

export interface ChatMessagePayload {
  messageId: string
  kind: 'private' | 'group' | 'system'
  from?: string
  fromId?: string
  to?: string
  toId?: string
  group?: string
  groupId?: string
  text: string
  contentType?: MessageContentType
  attachments?: AttachmentMeta[]
  sentAt: string
  editedAt?: string
}

export interface ClientEnvelope {
  v: 2
  action: string
  requestId?: string
  payload: Record<string, unknown>
}

export type ServerMessageType = 'ack' | 'event' | 'message' | 'error'

export interface ServerEnvelope {
  v: 2
  type: ServerMessageType
  requestId?: string | null
  payload: Record<string, unknown>
}

export interface ServerEventPayload {
  name: string
  data: Record<string, unknown>
}

export interface AuthTokensResponse {
  accessToken: string
  refreshToken: string
  expiresIn: number
}

export interface FileUploadResponse {
  fileId: string
  url: string
  fileName: string
  mimeType: string
  size: number
}

export interface HistoryMessageDto {
  messageId: string
  kind: 'private' | 'group' | 'system'
  from: string
  fromId?: string
  to?: string | null
  toId?: string | null
  group?: string | null
  groupId?: string | null
  text: string
  contentType: MessageContentType
  attachments: AttachmentMeta[]
  sentAt: string
  editedAt?: string
}

export interface MessageHistoryResponse {
  messages: HistoryMessageDto[]
}

export interface GroupInfo {
  id: string
  name: string
  isOwner: boolean
}

export interface UserSearchItem {
  id: string
  username: string
}

export interface UserSearchResponse {
  users: UserSearchItem[]
}

export interface UserProfileResponse {
  id: string
  username: string
}

export interface ResolveUsersResponse {
  users: UserProfileResponse[]
}

export interface GroupMembersResponse {
  members: string[]
}

export interface CreateGroupResponse {
  id: string
  name: string
}

export interface AuditEventDto {
  id: string
  type: string
  userId: string | null
  username: string | null
  payload: unknown
  createdAt: string
}

export interface AuditEventsResponse {
  events: AuditEventDto[]
}

export type ConversationKey = string

const UUID_RE =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i

export function isUuid(value: string): boolean {
  return UUID_RE.test(value)
}

export function normalizeGroupName(group: string): string {
  return group.trim().toLowerCase()
}

export function privateKey(userId: string): ConversationKey {
  return `private:${userId.toLowerCase()}`
}

export function groupKey(groupId: string): ConversationKey {
  return `group:${groupId.toLowerCase()}`
}

export function parseConversationKey(
  key: ConversationKey,
): { type: 'private'; userId: string } | { type: 'group'; groupId: string } | null {
  if (key.startsWith('private:')) {
    const userId = key.slice(8)
    return userId ? { type: 'private', userId } : null
  }
  if (key.startsWith('group:')) {
    const groupId = key.slice(6)
    return groupId ? { type: 'group', groupId } : null
  }
  return null
}

export function conversationToPath(key: ConversationKey): string {
  const parsed = parseConversationKey(key)
  if (!parsed) return '/chat'
  if (parsed.type === 'private') {
    return `/chat/p/${parsed.userId}`
  }
  return `/chat/g/${parsed.groupId}`
}

export function pathToConversationKey(pathname: string): ConversationKey | null {
  const privateMatch = /^\/chat\/p\/([^/]+)$/.exec(pathname)
  if (privateMatch) {
    return privateKey(decodeURIComponent(privateMatch[1]))
  }
  const groupMatch = /^\/chat\/g\/([^/]+)$/.exec(pathname)
  if (groupMatch) {
    return groupKey(decodeURIComponent(groupMatch[1]))
  }
  return null
}

export function isLegacyPrivateKey(key: ConversationKey): boolean {
  if (!key.startsWith('private:')) return false
  return !isUuid(key.slice(8))
}

export function isLegacyGroupKey(key: ConversationKey): boolean {
  if (!key.startsWith('group:')) return false
  return !isUuid(key.slice(6))
}

export const ATTACHMENT_PLACEHOLDER = '(attachment)'

export type OutgoingStatus = 'sending' | 'sent' | 'failed'

export interface UiMessage {
  id: string
  messageId?: string
  kind: 'private' | 'group' | 'system'
  from: string
  text: string
  contentType: MessageContentType
  attachments: AttachmentMeta[]
  sentAt: string
  editedAt?: string
  outgoing?: boolean
  status?: OutgoingStatus
  requestId?: string
}

export interface UserDirectoryEntry {
  username: string
}

export interface GroupDirectoryEntry {
  name: string
}
