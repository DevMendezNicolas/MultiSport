import basketCementoImg from '@/assets/create-courts/Basket_Court_Cemento.webp'
import basketMaderaImg from '@/assets/create-courts/Basket_Court_Madera.webp'
import futbolCourtImg from '@/assets/create-courts/Futbol_Court_Cesped.webp'
import futsalCourtImg from '@/assets/create-courts/Futsal_Court_Cemento.webp'
import padelCourtImg from '@/assets/create-courts/Padel_Court_Cristal.webp'
import tenisCementoImg from '@/assets/create-courts/Tenis_Court_Cemento.webp'
import tenisPastoImg from '@/assets/create-courts/Tenis_Court_Pasto.webp'
import tenisPolvoImg from '@/assets/create-courts/Tenis_Court_PolvoLadrillo.webp'
import voleyCourtImg from '@/assets/create-courts/Voley_Court.webp'

import stickerMultidisciplinaImg from '@/assets/court-stickers/sticker-multidisciplina.png'
import stickerFutbolImg from '@/assets/court-stickers/sticker-futbol.png'
import stickerHandballImg from '@/assets/court-stickers/sticker-handball.png'
import stickerBasketImg from '@/assets/court-stickers/sticker-basket.png'
import stickerVoleyImg from '@/assets/court-stickers/sticker-voley.png'
import stickerNatacionImg from '@/assets/court-stickers/sticker-natacion.png'
import stickerRaquetasImg from '@/assets/court-stickers/sticker-raquetas.png'
import stickerHockeyImg from '@/assets/court-stickers/sticker-hockey.png'

export const SURFACE_OPTIONS = [
  'Césped Sintético',
  'Césped Natural',
  'Cemento / Hormigón',
  'Parquet / Madera',
  'Polvo de Ladrillo',
  'Cristal / Blindex',
  'Pileta / Agua',
  'Arena',
] as const

export type CourtSurfaceOption = (typeof SURFACE_OPTIONS)[number]

export type CourtImageKind = 'sticker' | 'photo'

export type CourtImageKey =
  | 'sticker-multidisciplina'
  | 'sticker-futbol'
  | 'sticker-handball'
  | 'sticker-basket'
  | 'sticker-voley'
  | 'sticker-natacion'
  | 'sticker-raquetas'
  | 'sticker-hockey'
  | 'photo-futbol-cesped'
  | 'photo-futsal-cemento'
  | 'photo-padel-cristal'
  | 'photo-basket-cemento'
  | 'photo-basket-madera'
  | 'photo-tenis-cemento'
  | 'photo-tenis-pasto'
  | 'photo-tenis-polvo'
  | 'photo-voley'

export const DEFAULT_COURT_IMAGE_KEY: CourtImageKey = 'sticker-multidisciplina'

export interface CourtImageOption {
  key: CourtImageKey
  label: string
  kind: CourtImageKind
  imageUrl: string
  caption: string
}

export const COURT_STICKER_OPTIONS: readonly CourtImageOption[] = [
  {
    key: 'sticker-multidisciplina',
    label: 'Multidisciplina',
    kind: 'sticker',
    imageUrl: stickerMultidisciplinaImg,
    caption: 'Espacio Deportivo Multidisciplina',
  },
  {
    key: 'sticker-futbol',
    label: 'Fútbol / Futsal',
    kind: 'sticker',
    imageUrl: stickerFutbolImg,
    caption: 'Cancha de Fútbol / Futsal',
  },
  {
    key: 'sticker-raquetas',
    label: 'Pádel / Tenis',
    kind: 'sticker',
    imageUrl: stickerRaquetasImg,
    caption: 'Cancha de Pádel / Tenis',
  },
  {
    key: 'sticker-basket',
    label: 'Básquet',
    kind: 'sticker',
    imageUrl: stickerBasketImg,
    caption: 'Cancha de Básquet',
  },
  {
    key: 'sticker-voley',
    label: 'Vóley',
    kind: 'sticker',
    imageUrl: stickerVoleyImg,
    caption: 'Cancha de Vóley',
  },
  {
    key: 'sticker-handball',
    label: 'Handball',
    kind: 'sticker',
    imageUrl: stickerHandballImg,
    caption: 'Cancha de Handball',
  },
  {
    key: 'sticker-hockey',
    label: 'Hockey',
    kind: 'sticker',
    imageUrl: stickerHockeyImg,
    caption: 'Cancha de Hockey',
  },
  {
    key: 'sticker-natacion',
    label: 'Natación',
    kind: 'sticker',
    imageUrl: stickerNatacionImg,
    caption: 'Natatorio / Pileta de Natación',
  },
]

export const COURT_PHOTO_OPTIONS: readonly CourtImageOption[] = [
  {
    key: 'photo-futbol-cesped',
    label: 'Fútbol Césped',
    kind: 'photo',
    imageUrl: futbolCourtImg,
    caption: 'Campo de Fútbol sobre Césped',
  },
  {
    key: 'photo-futsal-cemento',
    label: 'Futsal Cemento',
    kind: 'photo',
    imageUrl: futsalCourtImg,
    caption: 'Cancha de Futsal sobre Cemento',
  },
  {
    key: 'photo-padel-cristal',
    label: 'Pádel Cristal',
    kind: 'photo',
    imageUrl: padelCourtImg,
    caption: 'Pista de Pádel con Cerramiento de Cristal',
  },
  {
    key: 'photo-basket-cemento',
    label: 'Básquet Cemento',
    kind: 'photo',
    imageUrl: basketCementoImg,
    caption: 'Cancha de Básquet sobre Cemento',
  },
  {
    key: 'photo-basket-madera',
    label: 'Básquet Parquet',
    kind: 'photo',
    imageUrl: basketMaderaImg,
    caption: 'Cancha de Básquet sobre Parquet',
  },
  {
    key: 'photo-tenis-cemento',
    label: 'Tenis Cemento',
    kind: 'photo',
    imageUrl: tenisCementoImg,
    caption: 'Cancha de Tenis sobre Cemento',
  },
  {
    key: 'photo-tenis-pasto',
    label: 'Tenis Césped',
    kind: 'photo',
    imageUrl: tenisPastoImg,
    caption: 'Cancha de Tenis sobre Césped',
  },
  {
    key: 'photo-tenis-polvo',
    label: 'Tenis Polvo Ladrillo',
    kind: 'photo',
    imageUrl: tenisPolvoImg,
    caption: 'Cancha de Tenis en Polvo de Ladrillo',
  },
  {
    key: 'photo-voley',
    label: 'Vóley',
    kind: 'photo',
    imageUrl: voleyCourtImg,
    caption: 'Cancha de Vóley Reglamentaria',
  },
]

export const ALL_COURT_IMAGE_OPTIONS: readonly CourtImageOption[] = [
  ...COURT_STICKER_OPTIONS,
  ...COURT_PHOTO_OPTIONS,
]

const COURT_IMAGE_MAP: Record<string, CourtImageOption> = Object.fromEntries(
  ALL_COURT_IMAGE_OPTIONS.map((opt) => [opt.key, opt])
)

export function normalizeCourtImageKey(rawKey?: string | null): CourtImageKey {
  if (!rawKey) return DEFAULT_COURT_IMAGE_KEY
  const normalized = rawKey.trim().toLowerCase()
  const found = COURT_IMAGE_MAP[normalized]
  return found ? found.key : DEFAULT_COURT_IMAGE_KEY
}

export function resolveCourtVisualByKey(imageKey?: string | null): CourtImageOption {
  const safeKey = normalizeCourtImageKey(imageKey)
  return COURT_IMAGE_MAP[safeKey] ?? COURT_STICKER_OPTIONS[0]
}
