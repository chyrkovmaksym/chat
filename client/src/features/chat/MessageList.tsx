import { useEffect, useRef, useState } from 'react'
import type { MessageContentType, UiMessage } from '@/entities/protocol'
import { MessageContent } from '@/features/chat/MessageContent'
import { getCurrentUsername } from '@/features/auth/tokenStorage'
import { Badge } from '@/shared/ui/badge'
import { Button } from '@/shared/ui/button'
import { useConfirm } from '@/shared/confirm/useConfirm'
import { ScrollArea } from '@/shared/ui/scroll-area'
import { cn } from '@/lib/utils'

function DeliveryBadge({
  msg,
  targetOnline,
}: {
  msg: UiMessage
  targetOnline: boolean
}) {
  if (!msg.outgoing || msg.kind !== 'private') return null
  if (msg.status === 'sending') {
    return <Badge variant="secondary">Sending</Badge>
  }
  if (msg.status === 'failed') {
    return <Badge variant="destructive">Failed</Badge>
  }
  if (msg.status === 'sent' && !targetOnline) {
    return (
      <Badge variant="warning" title="Recipient will get message when online">
        Offline
      </Badge>
    )
  }
  if (msg.status === 'sent') {
    return <Badge variant="success">Sent</Badge>
  }
  return null
}

function formatTime(sentAt: string): string {
  try {
    return new Date(sentAt).toLocaleTimeString([], {
      hour: '2-digit',
      minute: '2-digit',
    })
  } catch {
    return ''
  }
}

export function MessageList({
  messages,
  targetOnline,
  onEditMessage,
  onDeleteMessage,
}: {
  messages: UiMessage[]
  targetOnline: boolean
  onEditMessage?: (
    messageId: string,
    text: string,
    contentType: MessageContentType,
  ) => void
  onDeleteMessage?: (messageId: string) => void
}) {
  const bottomRef = useRef<HTMLDivElement>(null)
  const me = getCurrentUsername()
  const confirm = useConfirm()
  const [editingMessageId, setEditingMessageId] = useState<string | null>(null)
  const [editText, setEditText] = useState('')

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: 'smooth' })
  }, [messages.length])

  if (messages.length === 0) {
    return (
      <div className="flex flex-1 items-center justify-center p-8 text-sm text-[var(--color-muted-foreground)]">
        No messages yet. Say hello!
      </div>
    )
  }

  return (
    <ScrollArea className="flex-1 px-3 sm:px-4">
      <div className="flex flex-col gap-4 py-4">
        {messages.map((msg) => {
          if (msg.kind === 'system') {
            return (
              <div
                key={msg.id}
                className="py-1 text-center text-xs text-[var(--color-muted-foreground)]"
              >
                {msg.text}
              </div>
            )
          }
          const isMine = msg.outgoing || msg.from === me
          const isMarkdown = msg.contentType === 'text/markdown'
          const useNeutralBubble = isMarkdown
          const canModify =
            isMine &&
            !!msg.messageId &&
            msg.status !== 'sending' &&
            !!onEditMessage &&
            !!onDeleteMessage
          const isEditing = editingMessageId === msg.messageId

          return (
            <div
              key={msg.id}
              className={cn('flex flex-col gap-1', isMine ? 'items-end' : 'items-start')}
            >
              <div className="flex flex-wrap items-center gap-2 px-1 text-xs text-[var(--color-muted-foreground)]">
                <span className="font-medium">{isMine ? 'You' : msg.from}</span>
                <span>{formatTime(msg.sentAt)}</span>
                {msg.editedAt ? <span>(edited)</span> : null}
                <DeliveryBadge msg={msg} targetOnline={targetOnline} />
                {canModify && !isEditing ? (
                  <span className="flex gap-1">
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      className="h-6 px-2 text-xs"
                      onClick={() => {
                        setEditingMessageId(msg.messageId!)
                        setEditText(msg.text)
                      }}
                    >
                      Edit
                    </Button>
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      className="h-6 px-2 text-xs text-destructive hover:text-destructive"
                      onClick={() => {
                        void (async () => {
                          const ok = await confirm({
                            title: 'Delete message?',
                            description:
                              'This removes the message for everyone.',
                            confirmLabel: 'Delete',
                          })
                          if (!ok || !onDeleteMessage) return
                          onDeleteMessage(msg.messageId!)
                        })()
                      }}
                    >
                      Delete
                    </Button>
                  </span>
                ) : null}
              </div>
              {isEditing ? (
                <div className="flex w-full max-w-[min(85%,32rem)] flex-col gap-2">
                  <textarea
                    className="min-h-[4rem] w-full rounded-lg border border-[var(--color-border)] bg-[var(--color-background)] px-3 py-2 text-sm"
                    value={editText}
                    onChange={(e) => setEditText(e.target.value)}
                  />
                  <div className="flex gap-2">
                    <Button
                      type="button"
                      size="sm"
                      disabled={!editText.trim()}
                      onClick={() => {
                        const text = editText.trim()
                        if (!text || !onEditMessage) return
                        onEditMessage(msg.messageId!, text, msg.contentType)
                        setEditingMessageId(null)
                        setEditText('')
                      }}
                    >
                      Save
                    </Button>
                    <Button
                      type="button"
                      size="sm"
                      variant="outline"
                      onClick={() => {
                        setEditingMessageId(null)
                        setEditText('')
                      }}
                    >
                      Cancel
                    </Button>
                  </div>
                </div>
              ) : (
                <div
                  className={cn(
                    'max-w-[min(85%,32rem)] rounded-2xl px-3.5 py-2.5 shadow-sm',
                    useNeutralBubble
                      ? 'border border-[var(--color-border)] bg-[var(--color-card)] text-[var(--color-card-foreground)]'
                      : isMine
                        ? 'bg-[var(--color-primary)] text-[var(--color-primary-foreground)]'
                        : 'bg-[var(--color-muted)] text-[var(--color-foreground)]',
                  )}
                >
                  <MessageContent
                    text={msg.text}
                    contentType={msg.contentType}
                    attachments={msg.attachments}
                    markdownVariant={
                      useNeutralBubble
                        ? 'default'
                        : isMine
                          ? 'inBubble'
                          : 'default'
                    }
                  />
                </div>
              )}
            </div>
          )
        })}
        <div ref={bottomRef} />
      </div>
    </ScrollArea>
  )
}
