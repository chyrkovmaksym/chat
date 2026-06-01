import type {
  ConversationKey,
  GroupDirectoryEntry,
  UserDirectoryEntry,
} from '@/entities/protocol'
import { parseConversationKey } from '@/entities/protocol'

export function conversationTitle(
  key: ConversationKey | null,
  userDirectory: Record<string, UserDirectoryEntry>,
  groupDirectory: Record<string, GroupDirectoryEntry>,
): string {
  if (!key) return 'Chat'
  const parsed = parseConversationKey(key)
  if (!parsed) return 'Chat'
  if (parsed.type === 'private') {
    return (
      userDirectory[parsed.userId.toLowerCase()]?.username ??
      parsed.userId.slice(0, 8)
    )
  }
  const name = groupDirectory[parsed.groupId.toLowerCase()]?.name
  return name ? `#${name}` : `#${parsed.groupId.slice(0, 8)}`
}
