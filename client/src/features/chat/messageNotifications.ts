import { toast } from 'sonner'
import type { ChatMessagePayload, ConversationKey } from '@/entities/protocol'
import { ATTACHMENT_PLACEHOLDER, parseConversationKey } from '@/entities/protocol'
import {
  loadDesktopNotificationsEnabled,
  loadNotificationSoundEnabled,
} from '@/features/chat/notificationSettings'

export type OpenConversationHandler = (key: ConversationKey) => void

let openConversationHandler: OpenConversationHandler | null = null

export function setOpenConversationHandler(handler: OpenConversationHandler | null) {
  openConversationHandler = handler
}

function previewText(payload: ChatMessagePayload): string {
  const t = payload.text?.trim() ?? ''
  if (!t || t === ATTACHMENT_PLACEHOLDER) {
    if ((payload.attachments?.length ?? 0) > 0) return 'Attachment'
    return 'New message'
  }
  return t.length > 80 ? `${t.slice(0, 80)}…` : t
}

function titleForPayload(payload: ChatMessagePayload): string {
  if (payload.kind === 'group' && payload.group) {
    return `#${payload.group} · ${payload.from ?? ''}`
  }
  return payload.from ?? 'New message'
}

export function playNotificationSound() {
  if (!loadNotificationSoundEnabled()) return
  try {
    const ctx = new AudioContext()
    const osc = ctx.createOscillator()
    const gain = ctx.createGain()
    osc.connect(gain)
    gain.connect(ctx.destination)
    osc.frequency.value = 880
    gain.gain.value = 0.08
    osc.start()
    osc.stop(ctx.currentTime + 0.12)
    void ctx.close()
  } catch {
    /* ignore */
  }
}

export function showBrowserNotification(
  title: string,
  body: string,
  tag: string,
  onClick: () => void,
) {
  if (!loadDesktopNotificationsEnabled()) return
  if (!document.hidden) return
  if (typeof Notification === 'undefined') return
  if (Notification.permission !== 'granted') return

  try {
    const n = new Notification(title, { body, tag })
    n.onclick = () => {
      window.focus()
      onClick()
      n.close()
    }
  } catch {
    /* ignore */
  }
}

export function notifyIncomingMessage(
  payload: ChatMessagePayload,
  conversationKey: ConversationKey,
  options: { isActiveConversation: boolean },
) {
  if (payload.kind === 'system') return

  const parsed = parseConversationKey(conversationKey)
  if (!parsed) return

  const title = titleForPayload(payload)
  const description = previewText(payload)
  const open = () => openConversationHandler?.(conversationKey)

  const shouldToast =
    !options.isActiveConversation || document.hidden

  if (shouldToast) {
    playNotificationSound()
    toast.message(title, {
      description,
      duration: 6000,
      action: {
        label: 'Open',
        onClick: open,
      },
    })
  }

  showBrowserNotification(title, description, conversationKey, open)
}
