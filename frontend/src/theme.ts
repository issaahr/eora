import { createTheme } from '@mui/material/styles';
import type { CSSProperties } from 'react';

import { eoraTokens } from './theme/eoraTokens';

declare module '@mui/material/styles' {
  interface Palette {
    chrome: string;
  }

  interface PaletteOptions {
    chrome?: string;
  }

  interface TypographyVariants {
    amount: CSSProperties;
  }

  interface TypographyVariantsOptions {
    amount?: CSSProperties;
  }
}

declare module '@mui/material/Typography' {
  interface TypographyPropsVariantOverrides {
    amount: true;
  }
}

const { color, typography } = eoraTokens;
const heading = {
  fontFamily: typography.display,
  fontWeight: 400,
  lineHeight: typography.displayLineHeight,
};
const focus = {
  outline: `${eoraTokens.focusWidth} solid ${color.accent}`,
  outlineOffset: eoraTokens.focusOffset,
};

/** Tema Eora e padrões compartilhados pelos componentes MUI. */
export const theme = createTheme({
  spacing: eoraTokens.spacingUnit,
  breakpoints: { values: eoraTokens.breakpoints },
  palette: {
    mode: 'dark',
    primary: {
      main: color.accent,
      light: color.accentHover,
      dark: color.accentPressed,
      contrastText: color.background,
    },
    background: { default: color.background, paper: color.surface },
    chrome: color.chrome,
    text: { primary: color.ink, secondary: color.inkMuted },
    divider: color.rule,
    success: { main: color.success },
    error: { main: color.error },
    warning: { main: color.warning },
    info: { main: color.info },
  },
  shape: { borderRadius: eoraTokens.radius },
  typography: {
    fontFamily: typography.text,
    h1: { ...heading, fontSize: typography.displayLarge },
    h2: { ...heading, fontSize: typography.displayLarge },
    h3: { ...heading, fontSize: typography.displayMedium },
    h4: { ...heading, fontSize: typography.displayMedium },
    h5: { ...heading, fontSize: typography.displaySmall },
    h6: { ...heading, fontSize: typography.displaySmall },
    body1: { fontSize: typography.body, lineHeight: typography.bodyLineHeight },
    body2: { fontSize: typography.small, lineHeight: typography.bodyLineHeight },
    button: {
      fontSize: typography.label,
      fontWeight: 600,
      fontVariantCaps: 'all-small-caps',
      letterSpacing: typography.labelTracking,
      textTransform: 'none',
    },
    amount: {
      fontFamily: typography.numeric,
      fontSize: typography.amount,
      fontVariantNumeric: 'lining-nums tabular-nums',
    },
  },
  components: {
    MuiCssBaseline: {
      styleOverrides: (theme) => ({
        html: {
          [theme.breakpoints.down('sm')]: {
            scrollPaddingBottom: `calc(${eoraTokens.mobileNavigationHeight} + env(safe-area-inset-bottom))`,
          },
        },
        ':focus-visible': focus,
        '@media (prefers-reduced-motion: reduce)': {
          '*, *::before, *::after': { animationDuration: '0.01ms !important', transitionDuration: '0.01ms !important' },
        },
      }),
    },
    MuiButtonBase: {
      styleOverrides: {
        root: {
          '&.Mui-focusVisible': focus,
        },
      },
    },
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: {
        root: {
          minHeight: eoraTokens.touchTarget,
          '&.MuiButton-contained.MuiButton-colorPrimary': {
            '&:hover': { backgroundColor: color.accentHover },
            '&:active': { backgroundColor: color.accentPressed },
          },
        },
      },
    },
    MuiPaper: {
      styleOverrides: {
        root: { backgroundImage: 'none' },
      },
    },
    MuiToggleButton: {
      styleOverrides: {
        root: { minHeight: eoraTokens.touchTarget },
      },
    },
    MuiPaginationItem: {
      styleOverrides: {
        root: { minHeight: eoraTokens.touchTarget, minWidth: eoraTokens.touchTarget },
      },
    },
  },
});
