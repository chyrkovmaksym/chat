import { useEffect, useState } from 'react'
import type { AttachmentMeta, MessageContentType } from '@/entities/protocol'
import { ATTACHMENT_PLACEHOLDER } from '@/entities/protocol'
import { api, ApiError } from '@/shared/api/http'
import { MarkdownBody } from '@/shared/markdown/MarkdownBody'
import { Button } from '@/shared/ui/button'

function AttachmentView({ attachment }: { attachment: AttachmentMeta }) {
  const [blobUrl, setBlobUrl] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let revoked: string | null = null
    setError(null)
    api
      .downloadFile(attachment.fileId)
      .then((blob) => {
        revoked = URL.createObjectURL(blob)
        setBlobUrl(revoked)
      })
      .catch((err) => {
        const status = err instanceof ApiError ? err.status : 0
        setError(status ? `HTTP ${status}` : 'network error')
      })
    return () => {
      if (revoked) URL.revokeObjectURL(revoked)
    }
  }, [attachment.fileId])

  if (error) {
    return (
      <p className="text-xs text-[var(--color-muted-foreground)]">
        {attachment.fileName} (download failed: {error})
      </p>
    )
  }

  if (!blobUrl) {
    return (
      <p className="text-xs text-[var(--color-muted-foreground)]">Loading…</p>
    )
  }

  if (attachment.mimeType.startsWith('image/')) {
    return (
      <img
        src={blobUrl}
        alt={attachment.fileName}
        className="max-h-48 max-w-full rounded-md border border-[var(--color-border)]"
      />
    )
  }

  if (attachment.mimeType.startsWith('audio/')) {
    return <audio controls src={blobUrl} className="w-full max-w-sm" />
  }

  if (attachment.mimeType.startsWith('video/')) {
    return (
      <video
        controls
        src={blobUrl}
        className="max-h-64 max-w-full rounded-md border border-[var(--color-border)]"
      />
    )
  }

  return (
    <a href={blobUrl} download={attachment.fileName}>
      <Button variant="outline" size="sm" type="button">
        Download {attachment.fileName}
      </Button>
    </a>
  )
}

export function MessageContent({
  text,
  contentType,
  attachments,
  markdownVariant = 'default',
}: {
  text: string
  contentType: MessageContentType
  attachments: AttachmentMeta[]
  markdownVariant?: 'default' | 'inBubble'
}) {
  const showText =
    text.trim() !== '' &&
    !(attachments.length > 0 && text.trim() === ATTACHMENT_PLACEHOLDER)

  return (
    <div className="space-y-2">
      {showText &&
        (contentType === 'text/markdown' ? (
          <MarkdownBody variant={markdownVariant}>{text}</MarkdownBody>
        ) : (
          <p className="whitespace-pre-wrap text-left text-sm">{text}</p>
        ))}
      {attachments.map((a) => (
        <AttachmentView key={a.fileId} attachment={a} />
      ))}
    </div>
  )
}
