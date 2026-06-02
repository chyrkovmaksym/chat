import { useRef, useState } from 'react'
import { Paperclip, Send } from 'lucide-react'
import { MessageFormatToolbar } from '@/features/chat/MessageFormatToolbar'
import type { ConversationKey, MessageContentType } from '@/entities/protocol'
import { ATTACHMENT_PLACEHOLDER, parseConversationKey } from '@/entities/protocol'
import { useChatStore } from '@/features/chat/chatStore'
import { api } from '@/shared/api/http'
import { MarkdownBody } from '@/shared/markdown/MarkdownBody'
import { Button } from '@/shared/ui/button'
import { Input } from '@/shared/ui/input'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/shared/ui/tabs'
import { toast } from 'sonner'

export function Composer({
  conversationKey,
}: {
  conversationKey: ConversationKey | null
}) {
  const [text, setText] = useState('')
  const [contentType, setContentType] = useState<MessageContentType>('text/plain')
  const [uploading, setUploading] = useState(false)
  const [uploadPct, setUploadPct] = useState(0)
  const fileRef = useRef<HTMLInputElement>(null)
  const markdownRef = useRef<HTMLTextAreaElement>(null)

  const pendingAttachments = useChatStore((s) => s.pendingAttachments)
  const addPendingAttachment = useChatStore((s) => s.addPendingAttachment)
  const removePendingAttachment = useChatStore((s) => s.removePendingAttachment)
  const sendPrivate = useChatStore((s) => s.sendPrivate)
  const sendGroup = useChatStore((s) => s.sendGroup)
  const connectionStatus = useChatStore((s) => s.connectionStatus)

  const parsed = conversationKey
    ? parseConversationKey(conversationKey)
    : null

  const handleFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    if (!file) return
    e.target.value = ''
    setUploading(true)
    setUploadPct(0)
    try {
      const res = await api.uploadFile(file, setUploadPct)
      addPendingAttachment({
        fileId: res.fileId,
        fileName: res.fileName,
        mimeType: res.mimeType,
        size: res.size,
        url: res.url,
      })
      toast.success(`Uploaded ${res.fileName}`)
    } catch (err) {
      toast.error(err instanceof Error ? err.message : 'Upload failed')
    } finally {
      setUploading(false)
      setUploadPct(0)
    }
  }

  const handleSend = () => {
    const message = text.trim()
    if (!message && pendingAttachments.length === 0) return
    if (!parsed || connectionStatus !== 'connected') return

    const attachmentIds = pendingAttachments.map((a) => a.fileId)
    const body = message || ATTACHMENT_PLACEHOLDER

    if (parsed.type === 'private') {
      sendPrivate(parsed.userId, body, contentType, attachmentIds)
    } else {
      sendGroup(parsed.groupId, body, contentType, attachmentIds)
    }
    setText('')
  }

  if (!conversationKey) {
    return (
      <div className="shrink-0 border-t border-[var(--color-border)] bg-[var(--color-card)] p-4 text-center text-sm text-[var(--color-muted-foreground)]">
        Select a user or group to start chatting
      </div>
    )
  }

  return (
    <div className="shrink-0 border-t border-[var(--color-border)] bg-[var(--color-card)] p-3 shadow-[0_-4px_24px_-8px_rgba(0,0,0,0.08)] sm:p-4">
      {pendingAttachments.length > 0 && (
        <div className="mb-2 flex flex-wrap gap-2">
          {pendingAttachments.map((a) => (
            <span
              key={a.fileId}
              className="inline-flex items-center gap-1 rounded-lg bg-[var(--color-muted)] px-2 py-1 text-xs"
            >
              {a.fileName}
              <button
                type="button"
                className="text-[var(--color-destructive)]"
                onClick={() => removePendingAttachment(a.fileId)}
              >
                ×
              </button>
            </span>
          ))}
        </div>
      )}
      {uploading && (
        <p className="mb-2 text-xs text-[var(--color-muted-foreground)]">
          Uploading… {uploadPct}%
        </p>
      )}
      <Tabs
        value={contentType}
        onValueChange={(v) => setContentType(v as MessageContentType)}
      >
        <TabsList className="mb-2">
          <TabsTrigger value="text/plain">Plain</TabsTrigger>
          <TabsTrigger value="text/markdown">Markdown</TabsTrigger>
        </TabsList>
        <TabsContent value="text/plain" className="mt-0">
          <Input
            placeholder="Type a message…"
            value={text}
            onChange={(e) => setText(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault()
                handleSend()
              }
            }}
          />
        </TabsContent>
        <TabsContent value="text/markdown" className="mt-0 space-y-2">
          <MessageFormatToolbar
            value={text}
            onChange={setText}
            textareaRef={markdownRef}
          />
          <textarea
            ref={markdownRef}
            className="flex min-h-[88px] w-full rounded-lg border border-[var(--color-input)] bg-[var(--color-background)] px-3 py-2 text-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-ring)]"
            placeholder="Markdown message…"
            value={text}
            onChange={(e) => setText(e.target.value)}
          />
          <p className="text-xs text-[var(--color-muted-foreground)]">
            Supports **bold**, lists, `code`, and links.
          </p>
          {text.trim() && (
            <div className="max-h-32 overflow-y-auto rounded-lg border border-[var(--color-border)] bg-[var(--color-muted)]/40 p-3 sm:max-h-none">
              <p className="mb-2 text-xs font-medium text-[var(--color-muted-foreground)]">
                Preview
              </p>
              <MarkdownBody className="text-sm">{text}</MarkdownBody>
            </div>
          )}
        </TabsContent>
      </Tabs>
      <div className="mt-2 flex items-center gap-2">
        <input
          ref={fileRef}
          type="file"
          className="hidden"
          accept="image/*,audio/mpeg,audio/wav,video/mp4,video/webm,video/quicktime,video/*,application/pdf"
          onChange={handleFile}
        />
        <Button
          type="button"
          variant="outline"
          size="icon"
          onClick={() => fileRef.current?.click()}
          disabled={uploading || connectionStatus !== 'connected'}
        >
          <Paperclip className="h-4 w-4" />
        </Button>
        <Button
          type="button"
          className="flex-1"
          onClick={handleSend}
          disabled={connectionStatus !== 'connected'}
        >
          <Send className="mr-2 h-4 w-4" />
          Send
        </Button>
      </div>
    </div>
  )
}
