import type { UserDirectoryEntry } from '@/entities/protocol'

export function isPeerOnline(
  peerUserId: string,
  userDirectory: Record<string, UserDirectoryEntry>,
  onlineUsers: string[],
): boolean {
  const entry = userDirectory[peerUserId.toLowerCase()]
  if (entry?.username) {
    const name = entry.username.toLowerCase()
    return onlineUsers.some((u) => u.toLowerCase() === name)
  }
  return onlineUsers.some((online) => {
    const id = Object.entries(userDirectory).find(
      ([, e]) => e.username.toLowerCase() === online.toLowerCase(),
    )?.[0]
    return id === peerUserId.toLowerCase()
  })
}

/** Show peer-offline hint only when WS is up, presence is fresh, and reconnect debounce elapsed. */
export function shouldShowPeerOfflineHint(
  connectionStatus: string,
  presenceSynced: boolean,
  peerOfflineHintDebouncing: boolean,
  targetOnline: boolean,
): boolean {
  return (
    connectionStatus === 'connected' &&
    presenceSynced &&
    !peerOfflineHintDebouncing &&
    !targetOnline
  )
}

export function mergeOnlineUsernames(usernames: string[]): string[] {
  const byLower = new Map<string, string>()
  for (const u of usernames) {
    if (u) byLower.set(u.toLowerCase(), u)
  }
  return [...byLower.values()].sort((a, b) => a.localeCompare(b))
}

export function addOnlineUsername(existing: string[], username: string): string[] {
  const key = username.toLowerCase()
  if (existing.some((u) => u.toLowerCase() === key)) return existing
  return [...existing, username].sort((a, b) => a.localeCompare(b))
}
