export interface ComplexSportItemResponse {
  id: string
  name: string
  iconUrl: string | null
  maxPlayers: number
  isCustom: boolean
  isEnabled: boolean
  activeCourtsCount: number
  activeTournamentsCount: number
  futureBookingsCount: number
  activeRecurringRulesCount: number
}

export interface ComplexSportsCatalogResponse {
  enabledSports: ComplexSportItemResponse[]
  disabledBaseSports: ComplexSportItemResponse[]
}

export interface CreateCustomSportRequest {
  name: string
  maxPlayers: number
  iconUrl?: string | null
}

export interface UpdateCustomSportRequest {
  name: string
  maxPlayers: number
  iconUrl?: string | null
}
