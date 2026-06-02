import { useState } from 'react'
import { useChatNavigation } from '@/features/chat/useChatNavigation'
import { useChatStore } from '@/features/chat/chatStore'
import { UserSearchInput } from '@/features/chat/UserSearchInput'
import { getCurrentUsername } from '@/features/auth/tokenStorage'
import { Button } from '@/shared/ui/button'
import { useConfirm } from '@/shared/confirm/useConfirm'
import { cn } from '@/lib/utils'
import { toast } from 'sonner'

export function GroupChatActions({
  groupId,
  groupName,
  isOwner,
  onDeleted,
  showLeave = false,
  className,
}: {
  groupId: string
  groupName: string
  isOwner: boolean
  onDeleted?: () => void
  showLeave?: boolean
  className?: string
}) {
  const me = getCurrentUsername()
  const { closeConversation } = useChatNavigation()
  const addGroupMember = useChatStore((s) => s.addGroupMember)
  const deleteGroup = useChatStore((s) => s.deleteGroup)
  const leaveGroup = useChatStore((s) => s.leaveGroup)
  const confirm = useConfirm()
  const [inviteOpen, setInviteOpen] = useState(false)

  if (isOwner) {
    return (
      <div className={cn('flex flex-wrap items-center gap-2', className)}>
        <details
          open={inviteOpen}
          onToggle={(e) => setInviteOpen((e.target as HTMLDetailsElement).open)}
          className="w-full min-w-0 sm:w-auto"
        >
          <summary className="cursor-pointer list-none text-xs font-medium text-[var(--color-primary)] [&::-webkit-details-marker]:hidden">
            Invite member
          </summary>
          <div className="mt-2 min-w-0">
            <UserSearchInput
              excludeUsername={me}
              placeholder="Search user to invite…"
              onSelect={(_userId, username) => {
                void addGroupMember(groupId, username).catch((err) =>
                  toast.error(
                    err instanceof Error ? err.message : 'Failed to add member',
                  ),
                )
              }}
            />
          </div>
        </details>
        <Button
          type="button"
          variant="destructive"
          size="sm"
          className="shrink-0 text-xs"
          onClick={() => {
            void (async () => {
              const ok = await confirm({
                title: 'Delete group?',
                description: `#${groupName} and all messages will be removed for everyone.`,
                confirmLabel: 'Delete group',
              })
              if (!ok) return
              closeConversation()
              void deleteGroup(groupId)
                .then(() => onDeleted?.())
                .catch((err) =>
                  toast.error(
                    err instanceof Error ? err.message : 'Failed to delete',
                  ),
                )
            })()
          }}
        >
          Delete group
        </Button>
      </div>
    )
  }

  if (showLeave) {
    return (
      <div className={cn('flex flex-wrap gap-2', className)}>
        <Button
          type="button"
          variant="outline"
          size="sm"
          className="shrink-0 text-xs"
          onClick={() => {
            closeConversation()
            void leaveGroup(groupId)
          }}
        >
          Leave group
        </Button>
      </div>
    )
  }

  return null
}
