export function formatLapTime(seconds?: number | null): string {
  if (seconds == null || Number.isNaN(seconds)) return '—'
  const sign = seconds < 0 ? '-' : ''
  const abs = Math.abs(seconds)
  const minutes = Math.floor(abs / 60)
  const rest = abs - minutes * 60
  if (minutes === 0) return `${sign}${rest.toFixed(3)}`
  return `${sign}${minutes}:${rest.toFixed(3).padStart(6, '0')}`
}

export function formatDelta(seconds?: number | null): string {
  if (seconds == null || Number.isNaN(seconds)) return '—'
  const sign = seconds > 0 ? '+' : ''
  return `${sign}${seconds.toFixed(3)}`
}

export function formatPct(value?: number | null): string {
  if (value == null || Number.isNaN(value)) return '—'
  return `${(value * 100).toFixed(1)}%`
}

export function formatSpeed(mps?: number | null): string {
  if (mps == null || Number.isNaN(mps)) return '—'
  return `${(mps * 3.6).toFixed(1)} km/h`
}

export function formatNumber(value?: number | null, digits = 2): string {
  if (value == null || Number.isNaN(value)) return '—'
  return value.toFixed(digits)
}
