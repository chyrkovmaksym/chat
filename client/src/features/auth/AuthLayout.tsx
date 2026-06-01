import { Card, CardContent, CardHeader, CardTitle } from '@/shared/ui/card'

export function AuthLayout({
  title,
  children,
  footer,
}: {
  title: string
  children: React.ReactNode
  footer: React.ReactNode
}) {
  return (
    <div className="relative flex min-h-svh items-center justify-center overflow-hidden p-4">
      <div
        className="pointer-events-none absolute inset-0 bg-gradient-to-br from-[var(--color-primary)]/10 via-transparent to-[var(--color-muted)]/50"
        aria-hidden
      />
      <Card className="relative w-full max-w-md shadow-lg">
        <CardHeader className="space-y-1">
          <CardTitle className="text-2xl tracking-tight">{title}</CardTitle>
          <p className="text-sm text-[var(--color-muted-foreground)]">
            Parallel Chat — real-time messaging
          </p>
        </CardHeader>
        <CardContent className="space-y-4">{children}</CardContent>
        <div className="border-t border-[var(--color-border)] px-4 py-3 text-center text-sm">
          {footer}
        </div>
      </Card>
    </div>
  )
}
