import { useEffect, useState } from 'react'
import { api } from '@/shared/api/http'
import type { UserSearchItem } from '@/entities/protocol'
import { Input } from '@/shared/ui/input'
import { cn } from '@/lib/utils'

export function UserSearchInput({
  placeholder = 'Search users…',
  onSelect,
  excludeUsername,
  className,
}: {
  placeholder?: string
  onSelect: (userId: string, username: string) => void
  excludeUsername?: string | null
  className?: string
}) {
  const [query, setQuery] = useState('')
  const [results, setResults] = useState<UserSearchItem[]>([])
  const [loading, setLoading] = useState(false)

  useEffect(() => {
    const q = query.trim()
    if (q.length < 1) {
      setResults([])
      return
    }

    const timer = setTimeout(() => {
      setLoading(true)
      api
        .searchUsers(q)
        .then((res) => {
          setResults(
            res.users.filter((u) => u.username !== excludeUsername),
          )
        })
        .catch(() => setResults([]))
        .finally(() => setLoading(false))
    }, 300)

    return () => clearTimeout(timer)
  }, [query, excludeUsername])

  return (
    <div className={cn('space-y-1', className)}>
      <Input
        placeholder={placeholder}
        value={query}
        onChange={(e) => setQuery(e.target.value)}
        className="h-8 text-xs"
      />
      {loading && (
        <p className="text-xs text-[var(--color-muted-foreground)]">Searching…</p>
      )}
      {results.length > 0 && (
        <ul className="max-h-32 overflow-y-auto rounded-md border border-[var(--color-border)] bg-[var(--color-card)]">
          {results.map((user) => (
            <li key={user.id}>
              <button
                type="button"
                className="w-full px-2 py-1.5 text-left text-xs hover:bg-[var(--color-accent)]"
                onClick={() => {
                  onSelect(user.id, user.username)
                  setQuery('')
                  setResults([])
                }}
              >
                {user.username}
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
