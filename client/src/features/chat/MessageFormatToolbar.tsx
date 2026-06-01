import { Bold, Code, Heading2, Italic, Link, List } from 'lucide-react'
import { Button } from '@/shared/ui/button'

function wrapSelection(
  value: string,
  selectionStart: number,
  selectionEnd: number,
  before: string,
  after: string,
  placeholder: string,
): { next: string; cursor: number } {
  const selected = value.slice(selectionStart, selectionEnd)
  const insert = selected || placeholder
  const next =
    value.slice(0, selectionStart) + before + insert + after + value.slice(selectionEnd)
  const cursor = selectionStart + before.length + insert.length + after.length
  return { next, cursor }
}

export function MessageFormatToolbar({
  value,
  onChange,
  textareaRef,
}: {
  value: string
  onChange: (next: string) => void
  textareaRef: React.RefObject<HTMLTextAreaElement | null>
}) {
  const apply = (before: string, after: string, placeholder: string) => {
    const el = textareaRef.current
    const start = el?.selectionStart ?? value.length
    const end = el?.selectionEnd ?? value.length
    const { next, cursor } = wrapSelection(value, start, end, before, after, placeholder)
    onChange(next)
    requestAnimationFrame(() => {
      if (!el) return
      el.focus()
      el.setSelectionRange(cursor, cursor)
    })
  }

  return (
    <div className="overflow-x-auto pb-1">
      <div className="flex flex-nowrap gap-1">
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="h-7 px-2"
        title="Bold"
        onClick={() => apply('**', '**', 'bold')}
      >
        <Bold className="h-3.5 w-3.5" />
      </Button>
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="h-7 px-2"
        title="Italic"
        onClick={() => apply('*', '*', 'italic')}
      >
        <Italic className="h-3.5 w-3.5" />
      </Button>
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="h-7 px-2"
        title="Code"
        onClick={() => apply('`', '`', 'code')}
      >
        <Code className="h-3.5 w-3.5" />
      </Button>
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="h-7 px-2"
        title="Link"
        onClick={() => apply('[', '](url)', 'text')}
      >
        <Link className="h-3.5 w-3.5" />
      </Button>
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="h-7 px-2"
        title="List"
        onClick={() => {
          const el = textareaRef.current
          const start = el?.selectionStart ?? value.length
          const prefix = start > 0 && value[start - 1] !== '\n' ? '\n' : ''
          onChange(`${value.slice(0, start)}${prefix}- item\n${value.slice(start)}`)
        }}
      >
        <List className="h-3.5 w-3.5" />
      </Button>
      <Button
        type="button"
        variant="outline"
        size="sm"
        className="h-7 px-2"
        title="Heading"
        onClick={() => {
          const el = textareaRef.current
          const start = el?.selectionStart ?? value.length
          const lineStart = value.lastIndexOf('\n', start - 1) + 1
          const line = value.slice(lineStart, start)
          const heading = line.startsWith('## ') ? line : `## ${line || 'Heading'}`
          onChange(value.slice(0, lineStart) + heading + value.slice(start))
        }}
      >
        <Heading2 className="h-3.5 w-3.5" />
      </Button>
      </div>
    </div>
  )
}
