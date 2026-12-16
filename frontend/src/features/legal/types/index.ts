export type LegalDocumentId = 'terms' | 'privacy'

export interface LegalSection {
  id: string
  title: string
  paragraphs: string[]
  bullets?: string[]
}

export interface LegalDocument {
  id: LegalDocumentId
  route: '/terminos' | '/privacidad'
  tabLabel: string
  title: string
  summary: string
  sections: LegalSection[]
}

export interface LegalMetadata {
  brandName: string
  legalEntityName: string
  contactEmail: string
  jurisdiction: string
  version: string
  lastUpdated: string
  aaipAuthorityName: string
}
