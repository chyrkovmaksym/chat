import { useEffect, useState } from 'react'
import { Navigate, useParams } from 'react-router-dom'
import { isUuid, normalizeGroupName } from '@/entities/protocol'
import { useChatStore } from '@/features/chat/chatStore'
import { api } from '@/shared/api/http'

export function LegacyPrivateRedirect() {
  const { username } = useParams<{ username: string }>()
  const registerUser = useChatStore((s) => s.registerUser)
  const [targetId, setTargetId] = useState<string | null>(null)
  const decoded = username ? decodeURIComponent(username) : ''

  useEffect(() => {
    if (!decoded) {
      setTargetId('')
      return
    }
    api
      .resolveUsers([decoded])
      .then((res) => {
        const u = res.users[0]
        if (u) {
          registerUser(u.id, u.username)
          setTargetId(u.id)
        } else {
          setTargetId('')
        }
      })
      .catch(() => setTargetId(''))
  }, [decoded, registerUser])

  if (targetId === null) return null
  if (targetId) return <Navigate to={`/chat/p/${targetId}`} replace />
  return <Navigate to="/chat" replace />
}

export function LegacyGroupRedirect({ groupName }: { groupName: string }) {
  const groups = useChatStore((s) => s.groups)
  const decoded = decodeURIComponent(groupName)

  if (!decoded) return <Navigate to="/chat" replace />
  if (isUuid(decoded)) return <Navigate to={`/chat/g/${decoded}`} replace />

  const match = groups.find((g) => normalizeGroupName(g.name) === normalizeGroupName(decoded))
  if (match) return <Navigate to={`/chat/g/${match.id}`} replace />

  return <Navigate to="/chat" replace />
}
