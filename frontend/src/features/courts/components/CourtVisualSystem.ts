import basketCementoImg from '@/assets/create-courts/Basket_Court_Cemento.webp'
import basketMaderaImg from '@/assets/create-courts/Basket_Court_Madera.webp'
import futbolCourtImg from '@/assets/create-courts/Futbol_Court_Cesped.webp'
import futsalCourtImg from '@/assets/create-courts/Futsal_Court_Cemento.webp'
import padelCourtImg from '@/assets/create-courts/Padel_Court_Cristal.webp'
import tenisCementoImg from '@/assets/create-courts/Tenis_Court_Cemento.webp'
import tenisPastoImg from '@/assets/create-courts/Tenis_Court_Pasto.webp'
import tenisPolvoImg from '@/assets/create-courts/Tenis_Court_PolvoLadrillo.webp'
import voleyCourtImg from '@/assets/create-courts/Voley_Court.webp'

export const SURFACE_OPTIONS = [
  'Césped Sintético',
  'Césped Natural',
  'Cemento / Hormigón',
  'Parquet / Madera',
  'Polvo de Ladrillo',
  'Cristal / Blindex',
] as const

export type CourtSurfaceOption = (typeof SURFACE_OPTIONS)[number]

export interface CourtVisualResolution {
  imageUrl: string
  caption: string
}

function resolveBySurface(surface: string): CourtVisualResolution {
  if (surface.includes('cristal') || surface.includes('blindex') || surface.includes('vidrio')) {
    return {
      imageUrl: padelCourtImg,
      caption: 'Pista con Cerramiento de Cristal / Blindex',
    }
  }

  if (surface.includes('polvo') || surface.includes('ladrillo') || surface.includes('arcilla')) {
    return {
      imageUrl: tenisPolvoImg,
      caption: 'Cancha sobre Polvo de Ladrillo',
    }
  }

  if (surface.includes('madera') || surface.includes('parquet')) {
    return {
      imageUrl: basketMaderaImg,
      caption: 'Pista Indoor sobre Parquet / Madera',
    }
  }

  if (
    surface.includes('cemento') ||
    surface.includes('hormigón') ||
    surface.includes('hormigon') ||
    surface.includes('baldosa')
  ) {
    return {
      imageUrl: futsalCourtImg,
      caption: 'Pista Deportiva sobre Cemento / Hormigón',
    }
  }

  if (
    surface.includes('césped') ||
    surface.includes('cesped') ||
    surface.includes('pasto') ||
    surface.includes('sintético') ||
    surface.includes('sintetico')
  ) {
    return {
      imageUrl: futbolCourtImg,
      caption: 'Campo Deportivo sobre Césped',
    }
  }

  return {
    imageUrl: futbolCourtImg,
    caption: 'Instalación Deportiva',
  }
}

export function resolveCourtImage(sportName?: string, surfaceType?: string): CourtVisualResolution {
  const sport = (sportName || '').toLowerCase().trim()
  const surface = (surfaceType || '').toLowerCase().trim()

  // 1. BÁSQUET
  if (sport.includes('basket') || sport.includes('básquet') || sport.includes('basquet')) {
    if (surface.includes('madera') || surface.includes('parquet')) {
      return {
        imageUrl: basketMaderaImg,
        caption: 'Cancha de Básquetbol sobre Parquet / Madera',
      }
    }
    return {
      imageUrl: basketCementoImg,
      caption: 'Cancha de Básquetbol sobre Cemento / Hormigón',
    }
  }

  // 2. TENIS
  if (sport.includes('tenis')) {
    if (surface.includes('polvo') || surface.includes('ladrillo') || surface.includes('arcilla')) {
      return {
        imageUrl: tenisPolvoImg,
        caption: 'Cancha de Tenis en Polvo de Ladrillo',
      }
    }
    if (
      surface.includes('pasto') ||
      surface.includes('césped') ||
      surface.includes('cesped') ||
      surface.includes('sintético') ||
      surface.includes('sintetico')
    ) {
      return {
        imageUrl: tenisPastoImg,
        caption: 'Cancha de Tenis sobre Césped',
      }
    }
    return {
      imageUrl: tenisCementoImg,
      caption: 'Cancha de Tenis sobre Cemento / Pista Rápida',
    }
  }

  // 3. FÚTBOL / FUTSAL
  if (sport.includes('futsal')) {
    return {
      imageUrl: futsalCourtImg,
      caption: 'Cancha de Futsal / Fútbol de Salón',
    }
  }

  if (sport.includes('futbol') || sport.includes('fútbol')) {
    if (
      surface.includes('madera') ||
      surface.includes('parquet') ||
      surface.includes('cemento') ||
      surface.includes('hormigón') ||
      surface.includes('hormigon') ||
      surface.includes('baldosa')
    ) {
      return {
        imageUrl: futsalCourtImg,
        caption: 'Cancha de Futsal / Fútbol de Salón',
      }
    }
    return {
      imageUrl: futbolCourtImg,
      caption: 'Campo de Fútbol sobre Césped',
    }
  }

  // 4. PÁDEL
  if (sport.includes('padel') || sport.includes('pádel')) {
    return {
      imageUrl: padelCourtImg,
      caption: 'Pista de Pádel con Cerramiento Vidriado',
    }
  }

  // 5. VÓLEY
  if (
    sport.includes('voley') ||
    sport.includes('vóley') ||
    sport.includes('voleibol') ||
    sport.includes('volley')
  ) {
    return {
      imageUrl: voleyCourtImg,
      caption: 'Cancha de Vóley Reglamentaria',
    }
  }

  // 6. HANDBALL (utiliza pista reglamentaria indoor/lisa en lugar de básquet)
  if (sport.includes('handball') || sport.includes('balonmano')) {
    return {
      imageUrl: futsalCourtImg,
      caption: 'Pista Polideportiva de Handball',
    }
  }

  // 7. Sin deporte seleccionado (Paso 1) o deportes personalizados: resolver por superficie real
  return resolveBySurface(surface)
}
