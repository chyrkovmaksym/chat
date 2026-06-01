import { useLocation, useNavigate } from 'react-router-dom'
import type { ConversationKey } from '@/entities/protocol'
import { conversationToPath, pathToConversationKey } from '@/entities/protocol'
import { saveLastPath } from '@/features/chat/persistence'

export function useChatNavigation() {
  const navigate = useNavigate()
  const location = useLocation()
  const conversationKey = pathToConversationKey(location.pathname)

  const openConversation = (key: ConversationKey) => {
    const path = conversationToPath(key)
    saveLastPath(path)
    navigate(path)
  }

  const closeConversation = () => {
    navigate('/chat')
  }

  return {
    conversationKey,
    pathname: location.pathname,
    openConversation,
    closeConversation,
  }
}

/** @deprecated Use useChatNavigation */
export function useSelectConversation() {
  const { openConversation } = useChatNavigation()
  return openConversation
}
