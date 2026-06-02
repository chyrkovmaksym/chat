import { useState } from 'react'
import type { ConversationKey } from '@/entities/protocol'
import { groupKey } from '@/entities/protocol'
import { useChatNavigation } from '@/features/chat/useChatNavigation'
import { useChatStore } from '@/features/chat/chatStore'
import { Button } from '@/shared/ui/button'
import { Input } from '@/shared/ui/input'
import { Badge } from '@/shared/ui/badge'
import { ScrollArea } from '@/shared/ui/scroll-area'
import { cn } from '@/lib/utils'
import { toast } from 'sonner'

export function GroupsSidebar({
  className,
  conversationKey = null,
  onSelectConversation,
}: {
  className?: string
  conversationKey?: ConversationKey | null
  onSelectConversation?: (key: ConversationKey) => void
}) {
  const [newGroup, setNewGroup] = useState('')
  const [creating, setCreating] = useState(false)
  const { openConversation, closeConversation } = useChatNavigation()
  const groups = useChatStore((s) => s.groups)
  const createGroup = useChatStore((s) => s.createGroup)
  const leaveGroup = useChatStore((s) => s.leaveGroup)
  const getUnread = useChatStore((s) => s.getUnread)

  const select = onSelectConversation ?? openConversation

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault()
    const name = newGroup.trim()
    if (!name) return
    setCreating(true)
    try {
      const key = await createGroup(name)
      select(key)
      setNewGroup('')
    } catch (err) {
      toast.error(err instanceof Error ? err.message : 'Failed to create group')
    } finally {
      setCreating(false)
    }
  }

  return (
    <div className={cn('flex h-full min-h-0 flex-col', className)}>
      <div className="shrink-0 border-b border-[var(--color-border)] p-3">
        <h2 className="mb-2 text-sm font-semibold">Groups</h2>
        <form onSubmit={handleCreate} className="flex gap-1">
          <Input
            placeholder="New group name…"
            value={newGroup}
            onChange={(e) => setNewGroup(e.target.value)}
            className="h-8 text-xs"
          />
          <Button type="submit" size="sm" disabled={creating}>
            Create
          </Button>
        </form>
      </div>
      <ScrollArea className="min-h-0 flex-1">
        <ul className="p-2">
          {groups.length === 0 ? (
            <li className="px-2 py-4 text-center text-xs text-[var(--color-muted-foreground)]">
              Create a group to get started
            </li>
          ) : (
            groups.map((group) => {
              const key = groupKey(group.id)
              const active = conversationKey === key
              const unread = getUnread(key)
              return (
                <li key={group.id} className="mb-1">
                  <div
                    className={cn(
                      'flex items-center gap-1 rounded-md',
                      active && 'bg-[var(--color-accent)]',
                    )}
                  >
                    <button
                      type="button"
                      onClick={() => select(key)}
                      className="flex min-w-0 flex-1 items-center gap-2 truncate px-2 py-2 text-left text-sm transition-colors hover:bg-[var(--color-accent)]"
                    >
                      <span className="truncate">#{group.name}</span>
                      {group.isOwner && (
                        <Badge variant="secondary" className="shrink-0 text-[10px]">
                          owner
                        </Badge>
                      )}
                      {unread > 0 && (
                        <Badge variant="default" className="shrink-0">
                          {unread}
                        </Badge>
                      )}
                    </button>
                    {!group.isOwner && (
                      <Button
                        variant="ghost"
                        size="sm"
                        className="shrink-0 text-xs"
                        onClick={() => {
                          if (conversationKey === key) closeConversation()
                          void leaveGroup(group.id)
                        }}
                      >
                        Leave
                      </Button>
                    )}
                  </div>
                </li>
              )
            })
          )}
        </ul>
      </ScrollArea>
    </div>
  )
}
