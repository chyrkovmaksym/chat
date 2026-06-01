import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Hash, LogOut, MessageCircle, Settings, Users, Wifi, WifiOff } from 'lucide-react'
import type { ConversationKey, UiMessage } from '@/entities/protocol'
import { conversationToPath, parseConversationKey } from '@/entities/protocol'
import { conversationTitle } from '@/features/chat/conversationDisplay'
import { useChatNavigation } from '@/features/chat/useChatNavigation'
import { useChatStore } from '@/features/chat/chatStore'
import { Composer } from '@/features/chat/Composer'
import { GroupChatActions } from '@/features/chat/GroupChatActions'
import { GroupsSidebar } from '@/features/chat/GroupsSidebar'
import { MessageList } from '@/features/chat/MessageList'
import { UsersSidebar } from '@/features/chat/UsersSidebar'
import { shouldShowPeerOfflineHint } from '@/features/chat/presence'
import { saveLastPath } from '@/features/chat/persistence'
import { Badge } from '@/shared/ui/badge'
import { Button } from '@/shared/ui/button'
import {
  Dialog,
  DialogBody,
  DialogCloseButton,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from '@/shared/ui/dialog'
import { useConfirm } from '@/shared/confirm/useConfirm'
import { cn } from '@/lib/utils'
import { toast } from 'sonner'

type SidebarPanel = 'users' | 'groups' | null

export function ChatShell({
  me,
  conversationKey,
  messages,
  isLoading,
  connectionStatus,
  statusLabel,
  totalUnread,
  targetOnline,
  onLogout,
  logoutPending,
}: {
  me: string | null
  conversationKey: ConversationKey | null
  messages: UiMessage[]
  isLoading: boolean
  connectionStatus: string
  statusLabel: string
  totalUnread: number
  targetOnline: boolean
  onLogout: () => void
  logoutPending: boolean
}) {
  const { openConversation } = useChatNavigation()
  const [sidebarPanel, setSidebarPanel] = useState<SidebarPanel>(null)

  const userDirectory = useChatStore((s) => s.userDirectory)
  const groupDirectory = useChatStore((s) => s.groupDirectory)
  const parsed = conversationKey ? parseConversationKey(conversationKey) : null
  const title = conversationTitle(conversationKey, userDirectory, groupDirectory)

  const handleSelect = (key: ConversationKey) => {
    openConversation(key)
    setSidebarPanel(null)
  }

  return (
    <div className="flex h-svh flex-col bg-[var(--color-background)]">
      <header className="flex shrink-0 items-center gap-2 border-b border-[var(--color-border)] bg-[var(--color-background)]/80 px-3 py-2 shadow-sm backdrop-blur-md sm:px-4 sm:py-3">
        <h1 className="text-base font-semibold tracking-tight sm:text-lg">
          Parallel Chat
        </h1>
        {me && (
          <span className="hidden text-sm text-[var(--color-muted-foreground)] sm:inline">
            @{me}
          </span>
        )}
        {totalUnread > 0 && (
          <Badge variant="default" className="ml-1">
            {totalUnread} unread
          </Badge>
        )}
        <Badge
          variant={connectionStatus === 'connected' ? 'success' : 'secondary'}
          className="ml-auto flex items-center gap-1 text-xs"
          title={statusLabel}
        >
          {connectionStatus === 'connected' ? (
            <Wifi className="h-3 w-3" />
          ) : (
            <WifiOff className="h-3 w-3" />
          )}
          <span className="hidden sm:inline">{statusLabel}</span>
        </Badge>
        <Button
          variant="ghost"
          size="icon"
          className="h-8 w-8"
          asChild
          title="Settings"
        >
          <Link
            to="/settings"
            state={{ from: conversationKey ? conversationToPath(conversationKey) : '/chat' }}
            onClick={() => {
              if (conversationKey) saveLastPath(conversationToPath(conversationKey))
            }}
            aria-label="Settings"
          >
            <Settings className="h-4 w-4" />
          </Link>
        </Button>
        <Button
          variant="outline"
          size="icon"
          className="h-8 w-8 sm:hidden"
          onClick={onLogout}
          disabled={logoutPending}
          title="Logout"
          aria-label="Logout"
        >
          <LogOut className="h-4 w-4" />
        </Button>
        <Button
          variant="outline"
          size="sm"
          className="hidden sm:inline-flex"
          onClick={onLogout}
          disabled={logoutPending}
        >
          <LogOut className="mr-1 h-4 w-4" />
          Logout
        </Button>
      </header>

      <div className="flex min-h-0 flex-1">
        <aside className="hidden w-40 shrink-0 border-r border-[var(--color-border)] md:block lg:w-52 xl:w-60">
          <UsersSidebar conversationKey={conversationKey} />
        </aside>
        <aside className="hidden w-40 shrink-0 border-r border-[var(--color-border)] md:block lg:w-52 xl:w-60">
          <GroupsSidebar conversationKey={conversationKey} />
        </aside>

        <main className="flex min-h-0 min-w-0 flex-1 flex-col">
          <ChatMain
            title={title}
            parsed={parsed}
            targetOnline={targetOnline}
            messages={messages}
            isLoading={isLoading}
            conversationKey={conversationKey}
          />
        </main>
      </div>

      <nav className="relative flex shrink-0 border-t border-[var(--color-border)] bg-[var(--color-card)] md:hidden">
        <button
          type="button"
          onClick={() => setSidebarPanel('users')}
          className={cn(
            'flex flex-1 flex-col items-center gap-0.5 py-2 text-xs',
            sidebarPanel === 'users' && 'bg-[var(--color-accent)]',
          )}
        >
          <Users className="h-5 w-5" />
          Users
        </button>
        <button
          type="button"
          onClick={() => setSidebarPanel('groups')}
          className={cn(
            'flex flex-1 flex-col items-center gap-0.5 py-2 text-xs',
            sidebarPanel === 'groups' && 'bg-[var(--color-accent)]',
          )}
        >
          <Hash className="h-5 w-5" />
          Groups
        </button>
        <button
          type="button"
          onClick={() => setSidebarPanel(null)}
          className={cn(
            'relative flex flex-1 flex-col items-center gap-0.5 py-2 text-xs',
            sidebarPanel === null && 'bg-[var(--color-accent)]',
          )}
        >
          <MessageCircle className="h-5 w-5" />
          Chat
          {totalUnread > 0 && (
            <Badge
              variant="default"
              className="absolute right-4 top-1 h-4 min-w-4 px-1 text-[10px]"
            >
              {totalUnread}
            </Badge>
          )}
        </button>
      </nav>

      <Dialog
        open={sidebarPanel !== null}
        onOpenChange={(open) => !open && setSidebarPanel(null)}
      >
        <DialogContent className="md:hidden">
          <DialogHeader>
            <DialogTitle>
              {sidebarPanel === 'users' ? 'Users' : 'Groups'}
            </DialogTitle>
            <DialogCloseButton />
          </DialogHeader>
          <DialogBody>
            {sidebarPanel === 'users' && (
              <UsersSidebar
                className="h-full min-h-0"
                conversationKey={conversationKey}
                onSelectConversation={handleSelect}
              />
            )}
            {sidebarPanel === 'groups' && (
              <GroupsSidebar
                className="h-full min-h-0"
                conversationKey={conversationKey}
                onSelectConversation={handleSelect}
              />
            )}
          </DialogBody>
        </DialogContent>
      </Dialog>
    </div>
  )
}

function ChatMain({
  title,
  parsed,
  targetOnline,
  messages,
  isLoading,
  conversationKey,
}: {
  title: string
  parsed: ReturnType<typeof parseConversationKey>
  targetOnline: boolean
  messages: UiMessage[]
  isLoading: boolean
  conversationKey: ConversationKey | null
}) {
  const { closeConversation } = useChatNavigation()
  const deletePrivateConversation = useChatStore((s) => s.deletePrivateConversation)
  const editMessage = useChatStore((s) => s.editMessage)
  const deleteMessage = useChatStore((s) => s.deleteMessage)
  const fetchGroupMembers = useChatStore((s) => s.fetchGroupMembers)
  const confirm = useConfirm()
  const groups = useChatStore((s) => s.groups)
  const connectionStatus = useChatStore((s) => s.connectionStatus)
  const presenceSynced = useChatStore((s) => s.presenceSynced)
  const peerOfflineHintDebouncing = useChatStore((s) => s.peerOfflineHintDebouncing)
  const [members, setMembers] = useState<string[]>([])

  const groupMeta =
    parsed?.type === 'group'
      ? groups.find((g) => g.id.toLowerCase() === parsed.groupId.toLowerCase())
      : null

  useEffect(() => {
    if (parsed?.type !== 'group') {
      setMembers([])
      return
    }
    const groupId = parsed.groupId
    void fetchGroupMembers(groupId)
      .then(setMembers)
      .catch(() => setMembers([]))
  }, [parsed, fetchGroupMembers])

  return (
    <>
      <div className="shrink-0 border-b border-[var(--color-border)] px-3 py-3 sm:px-4">
        <div className="flex flex-col gap-2">
          <div className="flex items-start justify-between gap-2">
            <div className="min-w-0">
              <h2 className="text-lg font-semibold tracking-tight">{title}</h2>
              {parsed?.type === 'private' &&
                shouldShowPeerOfflineHint(
                  connectionStatus,
                  presenceSynced,
                  peerOfflineHintDebouncing,
                  targetOnline,
                ) && (
                  <p className="mt-1 text-xs text-amber-600 dark:text-amber-400">
                    User is offline — messages are queued on the server
                  </p>
                )}
              {parsed?.type === 'group' && members.length > 0 && (
                <p className="mt-1 text-xs text-[var(--color-muted-foreground)]">
                  Members: {members.join(', ')}
                </p>
              )}
              {!conversationKey && (
                <p className="mt-1 text-sm text-[var(--color-muted-foreground)]">
                  Select a user or group to start chatting
                </p>
              )}
            </div>
            {parsed?.type === 'private' && (
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="shrink-0 text-xs"
                onClick={() => {
                  void (async () => {
                    const peerLabel =
                      useChatStore.getState().userDirectory[
                        parsed.userId.toLowerCase()
                      ]?.username ?? parsed.userId
                    const ok = await confirm({
                      title: 'Delete chat?',
                      description: `Entire conversation with ${peerLabel} will be removed for both of you.`,
                      confirmLabel: 'Delete chat',
                    })
                    if (!ok) return
                    void deletePrivateConversation(parsed.userId)
                      .then(() => closeConversation())
                      .catch((err) =>
                        toast.error(
                          err instanceof Error ? err.message : 'Delete failed',
                        ),
                      )
                  })()
                }}
              >
                Delete chat
              </Button>
            )}
          </div>
          {parsed?.type === 'group' && groupMeta && (
            <GroupChatActions
              groupId={parsed.groupId}
              groupName={groupMeta.name}
              isOwner={groupMeta.isOwner}
              showLeave={!groupMeta.isOwner}
            />
          )}
        </div>
      </div>
      {isLoading ? (
        <div className="flex flex-1 items-center justify-center text-sm text-[var(--color-muted-foreground)]">
          Loading messages…
        </div>
      ) : (
        <MessageList
          messages={messages}
          targetOnline={targetOnline}
          onEditMessage={editMessage}
          onDeleteMessage={deleteMessage}
        />
      )}
      <Composer conversationKey={conversationKey} />
    </>
  )
}
