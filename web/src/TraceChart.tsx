import { useEffect, useRef } from 'react'
import uPlot from 'uplot'
import 'uplot/dist/uPlot.min.css'

type Series = {
  label: string
  values: number[]
  stroke: string
  dash?: number[]
}

type Props = {
  title: string
  x: number[]
  series: Series[]
  yLabel: string
  height?: number
  unavailable?: string | null
}

export function TraceChart({ title, x, series, yLabel, height = 148, unavailable }: Props) {
  const host = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!host.current || unavailable || series.length === 0 || x.length === 0) return

    const data: uPlot.AlignedData = [x, ...series.map((s) => s.values)]
    const plot = new uPlot(
      {
        width: host.current.clientWidth || 800,
        height,
        title,
        scales: { x: { time: false } },
        axes: [
          {
            stroke: '#8b93a7',
            grid: { stroke: '#242a36' },
            values: (_u, ticks) => ticks.map((t) => `${Math.round(t * 100)}%`),
          },
          {
            stroke: '#8b93a7',
            grid: { stroke: '#242a36' },
            label: yLabel,
            labelSize: 14,
          },
        ],
        series: [
          {},
          ...series.map((s) => ({
            label: s.label,
            stroke: s.stroke,
            width: 1.6,
            dash: s.dash,
          })),
        ],
        legend: { show: true },
        cursor: { drag: { x: true, y: false } },
      },
      data,
      host.current,
    )

    const onResize = () => {
      if (host.current) plot.setSize({ width: host.current.clientWidth, height })
    }
    window.addEventListener('resize', onResize)
    return () => {
      window.removeEventListener('resize', onResize)
      plot.destroy()
    }
  }, [title, x, series, yLabel, height, unavailable])

  if (unavailable) {
    return (
      <div className="chart-card unavailable">
        <div className="chart-title">{title}</div>
        <p>{unavailable}</p>
      </div>
    )
  }

  return (
    <div className="chart-card">
      <div ref={host} />
    </div>
  )
}

export function Histogram({
  title,
  bins,
  unavailable,
}: {
  title: string
  bins: { start: number; end: number; count: number }[]
  unavailable?: string | null
}) {
  if (unavailable) {
    return (
      <div className="chart-card unavailable">
        <div className="chart-title">{title}</div>
        <p>{unavailable}</p>
      </div>
    )
  }

  const max = Math.max(1, ...bins.map((b) => b.count))
  return (
    <div className="chart-card">
      <div className="chart-title">{title}</div>
      <div className="histogram">
        {bins.map((bin) => (
          <div
            key={`${bin.start}-${bin.end}`}
            className={`hbar ${bin.end <= 0 ? 'rebound' : 'bump'}`}
            style={{ height: `${(bin.count / max) * 100}%` }}
            title={`${bin.start.toFixed(3)} to ${bin.end.toFixed(3)} m/s: ${bin.count}`}
          />
        ))}
      </div>
      <div className="hist-axis">
        <span>Rebound −</span>
        <span>Shock velocity (m/s)</span>
        <span>+ Bump</span>
      </div>
    </div>
  )
}
