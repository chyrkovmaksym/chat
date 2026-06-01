import { useParams } from 'react-router-dom'
import { isUuid } from '@/entities/protocol'
import { ChatPage } from '@/features/chat/ChatPage'
import { LegacyGroupRedirect } from '@/features/chat/LegacyChatRedirect'

export function GroupChatRoute() {
  const { groupId } = useParams<{ groupId: string }>()
  if (groupId && !isUuid(groupId)) {
    return <LegacyGroupRedirect groupName={groupId} />
  }
  return <ChatPage />
}
