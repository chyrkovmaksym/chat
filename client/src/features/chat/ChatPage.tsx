import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { useLogout } from '@/features/auth/useAuth'
import { getAccessToken } from '@/features/auth/tokenStorage'
import { getSessionUsername } from '@/features/auth/authSession'
import { ChatShell } from '@/features/chat/ChatShell'
import { useChatStore } from '@/features/chat/chatStore'
import { parseConversationKey } from '@/entities/protocol'
import { useChatNavigation } from '@/features/chat/useChatNavigation'
import { saveLastPath } from '@/features/chat/persistence'
import { setOpenConversationHandler } from '@/features/chat/messageNotifications'
import { isPeerOnline } from '@/features/chat/presence'

export function ChatPage() {
  const location = useLocation()
  const me = getSessionUsername()
  const logout = useLogout()
  const { conversationKey, openConversation } = useChatNavigation()
  const connect = useChatStore((s) => s.connect)
  const disconnectWs = useChatStore((s) => s.disconnectWs)
  const listUsers = useChatStore((s) => s.listUsers)
  const activateConversation = useChatStore((s) => s.activateConversation)
  const getTotalUnread = useChatStore((s) => s.getTotalUnread)
  const totalUnread = getTotalUnread()
  const connectionStatus = useChatStore((s) => s.connectionStatus)
  const messagesByKey = useChatStore((s) => s.messagesByKey)
  const onlineUsers = useChatStore((s) => s.onlineUsers)
  const loadingConversation = useChatStore((s) => s.loadingConversation)

  useEffect(() => {
    setOpenConversationHandler(openConversation)
    return () => setOpenConversationHandler(null)
  }, [openConversation])

  useEffect(() => {
    document.title =
      totalUnread > 0 ? `(${totalUnread}) Parallel Chat` : 'Parallel Chat'
  }, [totalUnread])

  useEffect(() => {
    const token = getAccessToken()
    if (token) connect(token)
    return () => disconnectWs()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  useEffect(() => {
    const onVisibility = () => {
      if (
        document.visibilityState === 'visible' &&
        useChatStore.getState().connectionStatus === 'connected'
      ) {
        listUsers()
      }
    }
    document.addEventListener('visibilitychange', onVisibility)
    return () => document.removeEventListener('visibilitychange', onVisibility)
  }, [listUsers])

  useEffect(() => {
    if (conversationKey) {
      saveLastPath(location.pathname)
      activateConversation(conversationKey)
    } else {
      activateConversation(null)
    }
  }, [conversationKey, location.pathname, activateConversation])

  const messages = conversationKey
    ? (messagesByKey[conversationKey] ?? [])
    : []

  const parsedKey = conversationKey
    ? parseConversationKey(conversationKey)
    : null
  const userDirectory = useChatStore((s) => s.userDirectory)
  const targetOnline =
    parsedKey?.type === 'private'
      ? isPeerOnline(parsedKey.userId, userDirectory, onlineUsers)
      : true

  const statusLabel = {
    connected: 'Connected',
    connecting: 'Connecting…',
    reconnecting: 'Reconnecting…',
    disconnected: 'Disconnected',
  }[connectionStatus]

  const isLoading =
    conversationKey !== null && loadingConversation === conversationKey

  return (
    <ChatShell
      me={me}
      conversationKey={conversationKey}
      messages={messages}
      isLoading={isLoading}
      connectionStatus={connectionStatus}
      statusLabel={statusLabel}
      totalUnread={totalUnread}
      targetOnline={targetOnline}
      onLogout={() => logout.mutate()}
      logoutPending={logout.isPending}
    />
  )
}
