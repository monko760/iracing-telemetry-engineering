import { useEffect, useMemo, useState } from 'react'
import { api } from './api'
import { formatDelta, formatLapTime, formatNumber, formatPct, formatSpeed } from './format'
import { Histogram, TraceChart } from './TraceChart'
import type { SessionAnalysis, SetupCompare, StoredSession, TelemetryFolder } from './types'

type Tab = 'driving' | 'coaching' | 'engineering' | 'setup' | 'channels'

export default function App() {
  const [library, setLibrary] = useState<StoredSession[]>([])
  const [folder, setFolder] = useState<TelemetryFolder | null>(null)
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [analysis, setAnalysis] = useState<SessionAnalysis | null>(null)
  const [lap, setLap] = useState<number | null>(null)
  const [reference, setReference] = useState<number | null>(null)
  const [tab, setTab] = useState<Tab>('driving')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [compareId, setCompareId] = useState<string>('')
  const [setupDiff, setSetupDiff] = useState<SetupCompare | null>(null)
  const [pathInput, setPathInput] = useState('')

  const refreshLibrary = async () => {
    const [sessions, telemetry] = await Promise.all([api.library(), api.telemetryFolder()])
    setLibrary(sessions)
    setFolder(telemetry)
    return sessions
  }

  useEffect(() => {
    refreshLibrary().catch((err: Error) => setError(err.message))
  }, [])

  useEffect(() => {
    if (!selectedId) {
      setAnalysis(null)
      return
    }
    setBusy(true)
    api
      .analysis(selectedId, lap, reference)
      .then((result) => {
        setAnalysis(result)
        setLap(result.selectedLap ?? null)
        setReference(result.referenceLap ?? null)
        setError(null)
      })
      .catch((err: Error) => setError(err.message))
      .finally(() => setBusy(false))
  }, [selectedId, lap, reference])

  const openSession = (id: string) => {
    setSelectedId(id)
    setLap(null)
    setReference(null)
    setSetupDiff(null)
    setTab('driving')
  }

  const importAndOpen = async (action: () => Promise<StoredSession>) => {
    setBusy(true)
    try {
      const imported = await action()
      await refreshLibrary()
      openSession(imported.id)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Import failed')
    } finally {
      setBusy(false)
    }
  }

  const comparison = analysis?.comparison
  const distance = comparison?.distancePct ?? []

  const trace = (name: string, label: string, color: string, unitScale = 1) => {
    const pair = comparison?.traces[name]
    if (!pair || pair.unavailableReason) {
      return { unavailable: pair?.unavailableReason ?? `${name} is unavailable.`, series: [] as { label: string; values: number[]; stroke: string; dash?: number[] }[] }
    }
    const series = []
    if (pair.reference) {
      series.push({
        label: `Ref ${label}`,
        values: pair.reference.map((v) => v * unitScale),
        stroke: '#6f7c93',
        dash: [6, 4],
      })
    }
    if (pair.lap) {
      series.push({
        label,
        values: pair.lap.map((v) => v * unitScale),
        stroke: color,
      })
    }
    return { unavailable: null, series }
  }

  const selectedLap = analysis?.laps.find((item) => item.lapNumber === analysis.selectedLap)
  const changedSetup = useMemo(
    () => setupDiff?.rows.filter((row) => row.changed) ?? [],
    [setupDiff],
  )

  return (
    <div className="app">
      <header className="topbar">
        <div>
          <div className="brand">iRacing Studio</div>
          <div className="subtitle">Phase 1 · local post-session analysis</div>
        </div>
        {analysis && (
          <div className="session-meta">
            <strong>{analysis.summary.trackDisplayName}</strong>
            <span>{analysis.summary.carScreenName}</span>
            <span>{analysis.summary.driverName}</span>
            <span>{analysis.summary.tickRate} Hz</span>
            <span>{analysis.summary.recordCount.toLocaleString()} samples</span>
          </div>
        )}
      </header>

      <div className="shell">
        <aside className="library">
          <h2>Session library</h2>
          <p className="hint">
            Imported .ibt files are copied into the local studio database and can be reopened later.
          </p>
          <label className="file-btn">
            Open .ibt file
            <input
              type="file"
              accept=".ibt"
              onChange={(event) => {
                const file = event.target.files?.[0]
                if (file) void importAndOpen(() => api.importUpload(file))
                event.target.value = ''
              }}
            />
          </label>
          <div className="path-row">
            <input
              value={pathInput}
              onChange={(event) => setPathInput(event.target.value)}
              placeholder="Full path to a .ibt file"
            />
            <button
              type="button"
              onClick={() => pathInput && void importAndOpen(() => api.importPath(pathInput))}
            >
              Import path
            </button>
          </div>
          <div className="demo-row">
            <button type="button" onClick={() => void importAndOpen(async () => (await api.importDemo('full')).session)}>
              Load synthetic demo
            </button>
            <button type="button" onClick={() => void importAndOpen(async () => (await api.importDemo('alternate')).session)}>
              Alternate setup
            </button>
            <button type="button" onClick={() => void importAndOpen(async () => (await api.importDemo('minimal')).session)}>
              Missing channels
            </button>
          </div>
          <p className="hint warn">
            Demo sessions are synthetic fixtures that follow the documented .ibt layout. They are not real iRacing recordings.
          </p>

          <h3>iRacing telemetry folder</h3>
          <p className="path">{folder?.folder ?? 'Documents\\iRacing\\telemetry'}</p>
          {folder && !folder.exists && <p className="hint">That folder was not found on this machine.</p>}
          <ul className="file-list">
            {folder?.files.map((file) => (
              <li key={file.path}>
                <button type="button" onClick={() => void importAndOpen(() => api.importPath(file.path))}>
                  {file.name}
                </button>
              </li>
            ))}
          </ul>

          <h3>Imported sessions</h3>
          <ul className="session-list">
            {library.map((session) => (
              <li key={session.id} className={session.id === selectedId ? 'active' : ''}>
                <button type="button" onClick={() => openSession(session.id)}>
                  <strong>{session.trackDisplayName || session.displayName}</strong>
                  <span>
                    {session.carScreenName} · {session.setupName}
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </aside>

        <main className="studio">
          {error && <div className="banner error">{error}</div>}
          {busy && <div className="banner">Working…</div>}
          {!analysis && !busy && (
            <div className="empty">
              <h1>Open a telemetry file to start the analysis studio</h1>
              <p>
                The studio reads native iRacing .ibt files directly: header, discovered channels, 60 Hz samples, and the
                session YAML with car, track, conditions, and garage setup.
              </p>
            </div>
          )}

          {analysis && (
            <>
              <section className="conditions">
                <div><span>Air</span>{analysis.summary.airTemp || '—'}</div>
                <div><span>Track</span>{analysis.summary.trackTemp || '—'}</div>
                <div><span>Skies</span>{analysis.summary.skies || '—'}</div>
                <div><span>Humidity</span>{analysis.summary.humidity || '—'}</div>
                <div><span>Wind</span>{analysis.summary.wind || '—'}</div>
                <div><span>Setup</span>{analysis.summary.setupName || '—'}</div>
                <div><span>Best</span>{formatLapTime(analysis.consistency.bestLapTime)}</div>
                <div><span>Theo</span>{formatLapTime(analysis.consistency.theoreticalBest)}</div>
              </section>

              {analysis.warnings.length > 0 && (
                <div className="banner">{analysis.warnings.join(' ')}</div>
              )}

              <nav className="tabs">
                {(['driving', 'coaching', 'engineering', 'setup', 'channels'] as Tab[]).map((item) => (
                  <button
                    key={item}
                    type="button"
                    className={tab === item ? 'active' : ''}
                    onClick={() => setTab(item)}
                  >
                    {item}
                  </button>
                ))}
              </nav>

              <div className="studio-grid">
                <section className="laps">
                  <h2>Laps</h2>
                  <label>
                    Reference
                    <select
                      value={reference ?? ''}
                      onChange={(event) => setReference(Number(event.target.value))}
                    >
                      {analysis.laps.map((item) => (
                        <option key={item.lapNumber} value={item.lapNumber}>
                          Lap {item.lapNumber} · {formatLapTime(item.lapTime)}
                        </option>
                      ))}
                    </select>
                  </label>
                  <table>
                    <thead>
                      <tr>
                        <th>Lap</th>
                        <th>Time</th>
                        <th>Flags</th>
                      </tr>
                    </thead>
                    <tbody>
                      {analysis.laps.map((item) => (
                        <tr
                          key={`${item.lapNumber}-${item.startIndex}`}
                          className={item.lapNumber === analysis.selectedLap ? 'selected' : ''}
                          onClick={() => setLap(item.lapNumber)}
                        >
                          <td>{item.lapNumber}</td>
                          <td>{formatLapTime(item.lapTime)}</td>
                          <td>{item.flags.join(', ') || (item.validForComparison ? 'valid' : '—')}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                  {selectedLap && !selectedLap.validForComparison && (
                    <p className="hint warn">
                      This lap is flagged {selectedLap.flags.join(', ')}. Comparison is still shown, but it is excluded
                      from the session best and theoretical best.
                    </p>
                  )}
                </section>

                <section className="workspace">
                  {tab === 'driving' && comparison && (
                    <>
                      <TraceChart
                        title="Time delta vs reference"
                        x={distance}
                        yLabel="s"
                        series={[{ label: 'Delta', values: comparison.timeDelta, stroke: '#f0b429' }]}
                      />
                      <TraceChart title="Speed" x={distance} yLabel="km/h" {...trace('Speed', 'Speed', '#7dd3fc', 3.6)} />
                      <TraceChart title="Throttle" x={distance} yLabel="%" {...trace('Throttle', 'Throttle', '#4ade80', 100)} />
                      <TraceChart title="Brake" x={distance} yLabel="%" {...trace('Brake', 'Brake', '#f87171', 100)} />
                      <TraceChart
                        title="Steering"
                        x={distance}
                        yLabel="rad"
                        {...trace('SteeringWheelAngle', 'Steer', '#c4b5fd')}
                      />
                      <TraceChart title="Gear" x={distance} yLabel="gear" {...trace('Gear', 'Gear', '#f9a8d4')} />
                    </>
                  )}

                  {tab === 'coaching' && (
                    <>
                      <div className="panel">
                        <h2>Corner time-loss ranking</h2>
                        <table>
                          <thead>
                            <tr>
                              <th>Corner</th>
                              <th>Lap</th>
                              <th>Ref</th>
                              <th>Loss</th>
                            </tr>
                          </thead>
                          <tbody>
                            {analysis.timeLossRanking.map((row) => (
                              <tr key={row.name}>
                                <td>{row.name}</td>
                                <td>{formatLapTime(row.cornerTime)}</td>
                                <td>{formatLapTime(row.referenceCornerTime)}</td>
                                <td className={row.timeLoss > 0 ? 'loss' : 'gain'}>{formatDelta(row.timeLoss)}</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                      <div className="panel">
                        <h2>Coaching metrics</h2>
                        <table>
                          <thead>
                            <tr>
                              <th>Corner</th>
                              <th>Brake point</th>
                              <th>Peak brake</th>
                              <th>Trail release</th>
                              <th>Min speed</th>
                              <th>Throttle on</th>
                              <th>Coast</th>
                              <th>Loss</th>
                            </tr>
                          </thead>
                          <tbody>
                            {analysis.coaching.map((row) => (
                              <tr key={row.name}>
                                <td>{row.name}</td>
                                <td>{formatPct(row.brakingPointPct)}</td>
                                <td>{row.peakBrake == null ? '—' : `${(row.peakBrake * 100).toFixed(0)}%`}</td>
                                <td>{formatPct(row.trailBrakeReleasePct)}</td>
                                <td>{formatSpeed(row.minSpeedMps)}</td>
                                <td>{formatPct(row.throttleApplyPct)}</td>
                                <td>{row.coastSeconds == null ? '—' : `${row.coastSeconds.toFixed(2)} s`}</td>
                                <td>{formatDelta(row.timeLoss)}</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                      <div className="panel">
                        <h2>Stint consistency</h2>
                        <div className="stat-row">
                          <div><span>Valid laps</span>{analysis.consistency.validLapCount}</div>
                          <div><span>Mean</span>{formatLapTime(analysis.consistency.meanLapTime)}</div>
                          <div><span>Std dev</span>{formatNumber(analysis.consistency.stdDevLapTime, 3)} s</div>
                          <div><span>Range</span>{formatNumber(analysis.consistency.rangeLapTime, 3)} s</div>
                          <div><span>Theoretical</span>{formatLapTime(analysis.consistency.theoreticalBest)}</div>
                        </div>
                        <p className="hint">{analysis.consistency.theoreticalBestMethod}</p>
                        <table>
                          <thead>
                            <tr>
                              <th>Corner</th>
                              <th>Best</th>
                              <th>Mean</th>
                              <th>Std dev</th>
                            </tr>
                          </thead>
                          <tbody>
                            {analysis.consistency.cornerConsistency.map((row) => (
                              <tr key={row.name}>
                                <td>{row.name}</td>
                                <td>{formatLapTime(row.bestTime)}</td>
                                <td>{formatLapTime(row.meanTime)}</td>
                                <td>{formatNumber(row.stdDev, 3)} s</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                    </>
                  )}

                  {tab === 'engineering' && analysis.engineering && (
                    <>
                      <div className="panel">
                        <h2>Shock velocity histograms</h2>
                        <p className="hint">
                          Positive shock velocity is treated as bump/compression. Negative is rebound. Histograms use the
                          selected lap.
                        </p>
                        <div className="shock-grid">
                          {analysis.engineering.shocks.map((shock) => (
                            <div key={shock.corner}>
                              <Histogram
                                title={`${shock.corner} shock velocity`}
                                bins={shock.histogram}
                                unavailable={shock.available ? null : shock.unavailableReason}
                              />
                              {shock.available && (
                                <p className="hint">
                                  Bump {shock.bumpPercent.toFixed(1)}% · Rebound {shock.reboundPercent.toFixed(1)}% ·
                                  mean |v| {shock.meanAbsVelocity.toFixed(3)} m/s
                                </p>
                              )}
                            </div>
                          ))}
                        </div>
                      </div>

                      <div className="panel">
                        <h2>Ride height, rake, and possible bottoming</h2>
                        {analysis.engineering.rideHeight.available ? (
                          <>
                            <TraceChart
                              title="Ride height"
                              x={analysis.engineering.rideHeight.distancePct}
                              yLabel="mm"
                              series={Object.entries(analysis.engineering.rideHeight.heightsMm).map(([corner, values], index) => ({
                                label: corner,
                                values,
                                stroke: ['#7dd3fc', '#f9a8d4', '#4ade80', '#f0b429'][index % 4],
                              }))}
                            />
                            <TraceChart
                              title="Rake (rear − front)"
                              x={analysis.engineering.rideHeight.distancePct}
                              yLabel="mm"
                              series={[{ label: 'Rake', values: analysis.engineering.rideHeight.rakeMm, stroke: '#f0b429' }]}
                            />
                            <p className="hint">
                              Possible bottoming is flagged when a ride-height channel is at or below{' '}
                              {analysis.engineering.rideHeight.bottomingThresholdMm} mm.
                            </p>
                            {analysis.engineering.rideHeight.possibleBottoming.length === 0 ? (
                              <p>No samples crossed the bottoming threshold on this lap.</p>
                            ) : (
                              <ul>
                                {analysis.engineering.rideHeight.possibleBottoming.map((event) => (
                                  <li key={`${event.corner}-${event.distancePct}`}>
                                    {event.corner} from {formatPct(event.distancePct)} to {formatPct(event.endPct ?? event.distancePct)} · lowest {event.heightMm.toFixed(1)} mm
                                  </li>
                                ))}
                              </ul>
                            )}
                          </>
                        ) : (
                          <p className="unavailable-text">{analysis.engineering.rideHeight.unavailableReason}</p>
                        )}
                      </div>

                      <div className="panel">
                        <h2>Tire carcass temperatures, wear, and pressures</h2>
                        <p className="hint warn">{analysis.engineering.tires.snapshotNote}</p>
                        <table>
                          <thead>
                            <tr>
                              <th>Corner</th>
                              <th>Inside</th>
                              <th>Middle</th>
                              <th>Outside</th>
                              <th>Spread</th>
                              <th>Wear I/M/O</th>
                              <th>Hot / cold</th>
                            </tr>
                          </thead>
                          <tbody>
                            {analysis.engineering.tires.corners.map((tire) => (
                              <tr key={tire.corner}>
                                <td>{tire.corner}</td>
                                {tire.unavailableReason ? (
                                  <td colSpan={6}>{tire.unavailableReason}</td>
                                ) : (
                                  <>
                                    <td>{tire.carcassAvailable ? `${formatNumber(tire.tempInside, 1)} °C` : 'unavailable'}</td>
                                    <td>{tire.carcassAvailable ? `${formatNumber(tire.tempMiddle, 1)} °C` : 'unavailable'}</td>
                                    <td>{tire.carcassAvailable ? `${formatNumber(tire.tempOutside, 1)} °C` : 'unavailable'}</td>
                                    <td>{tire.spread == null ? '—' : `${tire.spread.toFixed(1)} °C`}</td>
                                    <td>
                                      {tire.wearAvailable
                                        ? `${formatNumber(tire.wearInside, 1)} / ${formatNumber(tire.wearMiddle, 1)} / ${formatNumber(tire.wearOutside, 1)}%`
                                        : 'unavailable'}
                                    </td>
                                    <td>
                                      {tire.pressureAvailable
                                        ? `${formatNumber(tire.hotPressureKpa, 0)} / ${formatNumber(tire.coldPressureKpa, 0)} kPa`
                                        : 'unavailable'}
                                    </td>
                                  </>
                                )}
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>

                      <div className="panel">
                        <h2>Understeer / oversteer indicator</h2>
                        <p className="hint">{analysis.engineering.balance.description}</p>
                        {analysis.engineering.balance.available ? (
                          <TraceChart
                            title="Calculated balance indicator"
                            x={analysis.engineering.balance.distancePct}
                            yLabel="index"
                            series={[
                              {
                                label: 'Balance',
                                values: analysis.engineering.balance.indicator,
                                stroke: '#fb7185',
                              },
                            ]}
                          />
                        ) : (
                          <p className="unavailable-text">{analysis.engineering.balance.unavailableReason}</p>
                        )}
                      </div>
                    </>
                  )}

                  {tab === 'setup' && (
                    <>
                      <div className="panel">
                        <h2>Garage setup from session YAML</h2>
                        <p className="hint">
                          {analysis.setup.setupName || 'Unnamed setup'}
                          {analysis.setup.modified === '1' ? ' · modified' : ''}
                        </p>
                        <table>
                          <thead>
                            <tr>
                              <th>Parameter</th>
                              <th>Value</th>
                            </tr>
                          </thead>
                          <tbody>
                            {Object.entries(analysis.setup.values).map(([key, value]) => (
                              <tr key={key}>
                                <td>{key.replace(/^CarSetup\./, '')}</td>
                                <td>{value}</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                      <div className="panel">
                        <h2>Compare setups</h2>
                        <div className="path-row">
                          <select value={compareId} onChange={(event) => setCompareId(event.target.value)}>
                            <option value="">Choose another imported session</option>
                            {library
                              .filter((session) => session.id !== selectedId)
                              .map((session) => (
                                <option key={session.id} value={session.id}>
                                  {session.trackDisplayName} · {session.setupName || session.displayName}
                                </option>
                              ))}
                          </select>
                          <button
                            type="button"
                            disabled={!selectedId || !compareId}
                            onClick={() => {
                              if (!selectedId || !compareId) return
                              api
                                .compareSetups(selectedId, compareId)
                                .then(setSetupDiff)
                                .catch((err: Error) => setError(err.message))
                            }}
                          >
                            Compare
                          </button>
                        </div>
                        {setupDiff && (
                          <>
                            <p className="hint">
                              {changedSetup.length} changed parameters between {setupDiff.left.setupName} and{' '}
                              {setupDiff.right.setupName}.
                            </p>
                            <table>
                              <thead>
                                <tr>
                                  <th>Parameter</th>
                                  <th>This session</th>
                                  <th>Other session</th>
                                </tr>
                              </thead>
                              <tbody>
                                {[...setupDiff.rows].sort((a, b) => Number(b.changed) - Number(a.changed)).map((row) => (
                                  <tr key={row.key} className={row.changed ? 'changed' : ''}>
                                    <td>{row.key.replace(/^CarSetup\./, '')}</td>
                                    <td>{row.left ?? '—'}</td>
                                    <td>{row.right ?? '—'}</td>
                                  </tr>
                                ))}
                              </tbody>
                            </table>
                          </>
                        )}
                      </div>
                    </>
                  )}

                  {tab === 'channels' && (
                    <div className="panel">
                      <h2>Discovered channels</h2>
                      <p className="hint">
                        Channels are read from this file. Missing channels stay unavailable; the studio does not invent
                        values.
                      </p>
                      <table>
                        <thead>
                          <tr>
                            <th>Channel</th>
                            <th>Status</th>
                            <th>Detail</th>
                          </tr>
                        </thead>
                        <tbody>
                          {analysis.channels.map((channel) => (
                            <tr key={channel.name}>
                              <td>{channel.name}</td>
                              <td>{channel.available ? 'available' : 'unavailable'}</td>
                              <td>{channel.available ? `${channel.description ?? ''} ${channel.unit ?? ''}` : channel.reason}</td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  )}
                </section>
              </div>
            </>
          )}
        </main>
      </div>
    </div>
  )
}
