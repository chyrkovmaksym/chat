import { useState } from 'react'
import type { ConversationKey } from '@/entities/protocol'
import { privateKey } from '@/entities/protocol'
import { useChatNavigation } from '@/features/chat/useChatNavigation'
import { useChatStore } from '@/features/chat/chatStore'
import { UserSearchInput } from '@/features/chat/UserSearchInput'
import { getCurrentUsername } from '@/features/auth/tokenStorage'
import { Badge } from '@/shared/ui/badge'
import { ScrollArea } from '@/shared/ui/scroll-area'
import { cn } from '@/lib/utils'

export function UsersSidebar({
  className,
  conversationKey = null,
  onSelectConversation,
}: {
  className?: string
  conversationKey?: ConversationKey | null
  onSelectConversation?: (key: ConversationKey) => void
}) {
  const me = getCurrentUsername()
  const { openConversation } = useChatNavigation()
  const onlineUsers = useChatStore((s) => s.onlineUsers)
  const getUnread = useChatStore((s) => s.getUnread)
  const userDirectory = useChatStore((s) => s.userDirectory)
  const resolvePrivateKey = useChatStore((s) => s.resolvePrivateKey)
  const registerUser = useChatStore((s) => s.registerUser)
  const [mode, setMode] = useState<'online' | 'search'>('search')

  const select = onSelectConversation ?? openConversation

  const othersOnline = onlineUsers.filter((u) => u !== me)

  return (
    <div className={cn('flex h-full min-h-0 flex-col', className)}>
      <div className="border-b border-[var(--color-border)] p-3">
        <h2 className="text-sm font-semibold">Users</h2>
        <div className="mt-2 flex gap-1 text-xs">
          <button
            type="button"
            className={cn(
              'rounded-md px-2 py-1',
              mode === 'search' && 'bg-[var(--color-accent)] font-medium',
            )}
            onClick={() => setMode('search')}
          >
            Search
          </button>
          <button
            type="button"
            className={cn(
              'rounded-md px-2 py-1',
              mode === 'online' && 'bg-[var(--color-accent)] font-medium',
            )}
            onClick={() => setMode('online')}
          >
            Online ({othersOnline.length})
          </button>
        </div>
        {mode === 'search' && (
          <div className="mt-2">
            <UserSearchInput
              excludeUsername={me}
              onSelect={(userId, username) => {
                registerUser(userId, username)
                select(privateKey(userId))
              }}
            />
          </div>
        )}
      </div>
      <ScrollArea className="min-h-0 flex-1">
        {mode === 'online' ? (
          <ul className="p-2">
            {othersOnline.length === 0 ? (
              <li className="px-2 py-4 text-center text-xs text-[var(--color-muted-foreground)]">
                No other users online
              </li>
            ) : (
              othersOnline.map((username) => {
                const cachedId = Object.entries(userDirectory).find(
                  ([, e]) => e.username === username,
                )?.[0]
                const key = cachedId ? privateKey(cachedId) : null
                const active = key !== null && conversationKey === key
                const unread = key ? getUnread(key) : 0
                return (
                  <li key={username} className="mb-1">
                    <button
                      type="button"
                      onClick={() => {
                        void resolvePrivateKey(username).then((resolved) => {
                          if (resolved) select(resolved)
                        })
                      }}
                      className={cn(
                        'flex w-full items-center gap-2 rounded-md px-2 py-2 text-left text-sm transition-colors hover:bg-[var(--color-accent)]',
                        active && 'bg-[var(--color-accent)] font-medium',
                      )}
                    >
                      <span className="truncate">{username}</span>
                      <Badge variant="success" className="ml-auto shrink-0 text-[10px]">
                        online
                      </Badge>
                      {unread > 0 && (
                        <Badge variant="default" className="shrink-0">
                          {unread}
                        </Badge>
                      )}
                    </button>
                  </li>
                )
              })
            )}
          </ul>
        ) : (
          <p className="px-3 py-4 text-xs text-[var(--color-muted-foreground)]">
            Type to find any registered user, not only those online.
          </p>
        )}
      </ScrollArea>
    </div>
  )
}
