import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import rehypeSanitize from 'rehype-sanitize'
import { cn } from '@/lib/utils'

export function MarkdownBody({
  children,
  variant = 'default',
  className,
}: {
  children: string
  variant?: 'default' | 'inBubble'
  className?: string
}) {
  return (
    <div
      className={cn(
        'prose-chat text-left',
        variant === 'inBubble' && 'prose-chat-invert',
        className,
      )}
    >
      <ReactMarkdown remarkPlugins={[remarkGfm]} rehypePlugins={[rehypeSanitize]}>
        {children}
      </ReactMarkdown>
    </div>
  )
}
