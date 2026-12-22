export type StoredSession = {
  id: string
  displayName: string
  sourcePath: string
  storedPath: string
  importedAtUtc: string
  trackDisplayName: string
  carScreenName: string
  driverName: string
  setupName: string
  tickRate: number
  recordCount: number
}

export type DetectedLap = {
  lapNumber: number
  startIndex: number
  endIndex: number
  lapTime: number
  coverage: number
  incomplete: boolean
  pitLap: boolean
  offTrack: boolean
  validForComparison: boolean
  flags: string[]
}

export type CornerSegment = {
  index: number
  name: string
  startPct: number
  apexPct: number
  endPct: number
}

export type TracePair = {
  lap?: number[] | null
  reference?: number[] | null
  unavailableReason?: string | null
}

export type LapComparison = {
  distancePct: number[]
  timeDelta: number[]
  traces: Record<string, TracePair>
}

export type CornerCoachMetrics = {
  cornerIndex: number
  name: string
  brakingPointPct?: number | null
  peakBrake?: number | null
  trailBrakeReleasePct?: number | null
  minSpeedMps?: number | null
  throttleApplyPct?: number | null
  coastSeconds?: number | null
  cornerTime: number
  referenceCornerTime?: number | null
  timeLoss?: number | null
  unavailableReason?: string | null
}

export type TimeLossRank = {
  name: string
  timeLoss: number
  cornerTime: number
  referenceCornerTime: number
}

export type HistogramBin = {
  start: number
  end: number
  count: number
}

export type ShockCornerReport = {
  corner: string
  available: boolean
  unavailableReason?: string | null
  histogram: HistogramBin[]
  bumpPercent: number
  reboundPercent: number
  meanAbsVelocity: number
}

export type RideHeightReport = {
  available: boolean
  unavailableReason?: string | null
  distancePct: number[]
  heightsMm: Record<string, number[]>
  rakeMm: number[]
  possibleBottoming: { corner: string; distancePct: number; endPct?: number; heightMm: number }[]
  bottomingThresholdMm: number
}

export type TireCornerSnapshot = {
  corner: string
  carcassAvailable: boolean
  wearAvailable: boolean
  pressureAvailable: boolean
  unavailableReason?: string | null
  tempInside?: number | null
  tempMiddle?: number | null
  tempOutside?: number | null
  spread?: number | null
  wearInside?: number | null
  wearMiddle?: number | null
  wearOutside?: number | null
  hotPressureKpa?: number | null
  coldPressureKpa?: number | null
}

export type EngineeringReport = {
  shocks: ShockCornerReport[]
  rideHeight: RideHeightReport
  tires: {
    snapshotNote: string
    corners: TireCornerSnapshot[]
    snapshotSessionTime: number
  }
  balance: {
    available: boolean
    description: string
    unavailableReason?: string | null
    distancePct: number[]
    indicator: number[]
  }
}

export type ChannelAvailability = {
  name: string
  available: boolean
  unit?: string | null
  description?: string | null
  reason?: string | null
}

export type SessionAnalysis = {
  summary: {
    sourcePath: string
    tickRate: number
    recordCount: number
    variableCount: number
    trackDisplayName: string
    trackConfig: string
    trackLength: string
    carScreenName: string
    driverName: string
    setupName: string
    airTemp: string
    trackTemp: string
    skies: string
    humidity: string
    wind: string
    eventType: string
  }
  laps: DetectedLap[]
  corners: CornerSegment[]
  selectedLap?: number | null
  referenceLap?: number | null
  comparison?: LapComparison | null
  consistency: {
    validLapCount: number
    bestLapTime?: number | null
    meanLapTime?: number | null
    stdDevLapTime?: number | null
    rangeLapTime?: number | null
    theoreticalBest?: number | null
    theoreticalBestMethod: string
    sectorBests: { name: string; lapNumber: number; time: number }[]
    cornerConsistency: { name: string; meanTime: number; stdDev: number; bestTime: number }[]
  }
  engineering?: EngineeringReport | null
  coaching: CornerCoachMetrics[]
  timeLossRanking: TimeLossRank[]
  setup: {
    setupName: string
    modified: string
    values: Record<string, string>
  }
  channels: ChannelAvailability[]
  warnings: string[]
}

export type SetupCompare = {
  left: { id: string; displayName: string; setupName: string }
  right: { id: string; displayName: string; setupName: string }
  rows: { key: string; left?: string | null; right?: string | null; changed: boolean }[]
}

export type TelemetryFolder = {
  folder: string
  exists: boolean
  files: { path: string; name: string; sizeBytes: number; modifiedUtc: string }[]
}
