import { useTheme } from '@mui/material/styles';

import { eoraTokens } from '../theme/eoraTokens';

/** Marca da barra do app, com a geometria do SVG da V0. */
export function EoraMark() {
  const { palette } = useTheme();

  return (
    <svg
      aria-hidden="true"
      focusable="false"
      viewBox="0 0 120 120"
      width={eoraTokens.markSize}
      height={eoraTokens.markSize}
    >
      <g transform="translate(8 -1)">
        <circle cx="60" cy="62" r="40" fill={palette.text.primary} />
        <circle cx="60" cy="62" r="16" fill={palette.chrome} />
        <path d="M64 52a11 11 0 1 0 6 18a9 9 0 1 1 -6 -18z" fill={palette.primary.main} />
        <path d="M49.0 22.0L53.8 21.0L54.5 31.0z" fill={palette.chrome} />
        <path d="M67.3 21.2L72.7 22.5L67.9 34.6z" fill={palette.chrome} />
        <path d="M85.9 29.6L89.5 32.9L81.9 39.3z" fill={palette.chrome} />
        <path d="M98.0 45.4L99.8 50.3L88.1 52.9z" fill={palette.chrome} />
        <path
          d="M94.2 73.1A36 36 0 0 1 34.1 87.0"
          fill="none"
          stroke={palette.chrome}
          strokeWidth="18"
          strokeLinecap="round"
        />
        <path
          d="M94.2 73.1A36 36 0 0 1 34.1 87.0"
          fill="none"
          stroke={palette.text.primary}
          strokeWidth="13.5"
          strokeLinecap="round"
        />
        <path d="M77.2 84.1L87.1 96.7" stroke={palette.chrome} strokeWidth="5" strokeLinecap="butt" />
        <path d="M64.9 89.6L67.6 105.3" stroke={palette.chrome} strokeWidth="5" strokeLinecap="butt" />
        <path d="M51.3 88.6L46.4 103.8" stroke={palette.chrome} strokeWidth="5" strokeLinecap="butt" />
        <path
          d="M12.6 73.3A18.5 18.5 0 0 1 12.4 61.3C14.9 53.7 12 48 13 41L24.3 49.4A18.5 18.5 0 0 1 35.7 49.4L47 41C48 48 45.1 53.7 47.6 61.3A18.5 18.5 0 1 1 12.6 73.3z"
          fill={palette.chrome}
          stroke={palette.chrome}
          strokeWidth="5.2"
          strokeLinejoin="round"
        />
        <path
          d="M12.6 73.3A18.5 18.5 0 0 1 12.4 61.3C14.9 53.7 12 48 13 41L24.3 49.4A18.5 18.5 0 0 1 35.7 49.4L47 41C48 48 45.1 53.7 47.6 61.3A18.5 18.5 0 1 1 12.6 73.3z"
          fill={palette.text.primary}
          stroke={palette.text.primary}
          strokeWidth="1.6"
          strokeLinejoin="round"
        />
        <path
          d="M25 52l1.5 5.5M30 50.5v7M35 52l-1.5 5.5"
          stroke={palette.chrome}
          strokeWidth="2.4"
          strokeLinecap="round"
        />
        <path
          d="M20.5 67q4 4 8 0M31.5 67q4 4 8 0"
          fill="none"
          stroke={palette.chrome}
          strokeWidth="2.6"
          strokeLinecap="round"
        />
        <path d="M27 73h6l-3 3.2z" fill={palette.primary.main} />
      </g>
    </svg>
  );
}
