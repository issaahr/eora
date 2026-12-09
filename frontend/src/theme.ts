import { createTheme, lighten } from '@mui/material/styles';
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
    h1: {
      ...heading,
      fontSize: `clamp(${typography.displayMedium}, 4vw, ${typography.displayLarge})`,
      overflowWrap: 'anywhere',
      textWrap: 'balance',
    },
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
          '&.MuiButton-outlined': { borderWidth: 2, color: color.ink, borderColor: 'currentColor' },
          '&.MuiButton-contained.MuiButton-colorPrimary': {
            '&:hover': { backgroundColor: color.accentHover },
            '&:active': { backgroundColor: color.accentPressed },
          },
          '&.MuiButton-contained.MuiButton-colorError:not(.Mui-disabled)': {
            backgroundColor: color.danger,
            color: color.ink,
            '&:hover': { backgroundColor: lighten(color.danger, 0.12) },
          },
        },
      },
    },
    MuiTextField: {
      defaultProps: { size: 'small', slotProps: { inputLabel: { shrink: true } } },
    },
    MuiInputLabel: {
      styleOverrides: {
        root: {
          position: 'static',
          transform: 'none',
          maxWidth: '100%',
          marginBottom: 4,
          fontVariantCaps: 'all-small-caps',
          letterSpacing: typography.labelTracking,
          color: color.inkMuted,
        },
      },
    },
    MuiOutlinedInput: {
      styleOverrides: {
        root: {
          minHeight: eoraTokens.touchTarget,
          '& legend': { display: 'none' },
          '& fieldset': { top: 0 },
          '& .MuiOutlinedInput-notchedOutline': { borderWidth: 2, borderColor: color.ink },
        },
      },
    },
    MuiAlert: {
      defaultProps: { variant: 'outlined' },
      styleOverrides: {
        root: { minWidth: 0, alignItems: 'center', borderWidth: 2, borderLeftWidth: 5, paddingBlock: 2 },
        message: { overflowWrap: 'anywhere' },
      },
    },
    MuiPaper: {
      styleOverrides: {
        root: { backgroundImage: 'none' },
      },
    },
    MuiLinearProgress: {
      styleOverrides: {
        root: { height: 14, border: '2px solid', color: color.ink, backgroundColor: 'transparent' },
        bar: { backgroundColor: 'transparent', backgroundImage: eoraTokens.ledger.categoryHatches[0] },
      },
    },
    MuiDialog: {
      styleOverrides: {
        paper: ({ theme }) => {
          const margin = theme.spacing(eoraTokens.dialog.mobileMargin);
          const mobileSize = `calc(100% - ${margin} - ${margin})`;
          const rule = `${eoraTokens.dialog.frameWidth} solid ${color.ink}`;

          return {
            maxWidth: 'min(100%, 30rem)',
            border: rule,
            outline: rule,
            outlineOffset: theme.spacing(1),
            boxShadow: 'none',
            [theme.breakpoints.down('sm')]: {
              margin,
              maxHeight: mobileSize,
              '&.MuiDialog-paperFullWidth': { width: mobileSize },
            },
          };
        },
      },
    },
    MuiDialogTitle: {
      styleOverrides: {
        root: ({ theme }) => ({
          ...theme.typography.h3,
          fontSize: typography.dialogTitle,
          textWrap: 'balance',
          overflowWrap: 'anywhere',
          padding: theme.spacing(eoraTokens.dialog.inset),
        }),
      },
    },
    MuiDialogContent: {
      styleOverrides: {
        root: ({ theme }) => ({
          '&.MuiDialogContent-dividers': { padding: theme.spacing(eoraTokens.dialog.inset), border: 0 },
        }),
      },
    },
    MuiDialogActions: {
      defaultProps: { disableSpacing: true },
      styleOverrides: {
        root: ({ theme }) => ({
          flexWrap: 'wrap',
          gap: theme.spacing(2),
          padding: theme.spacing(eoraTokens.dialog.inset),
          '& > .MuiButton-root': { minWidth: 0, maxWidth: '100%', overflowWrap: 'anywhere' },
          [theme.breakpoints.down('sm')]: { '& > .MuiButton-root': { flexGrow: 1 } },
        }),
      },
    },
    MuiToggleButton: {
      styleOverrides: {
        root: {
          minHeight: eoraTokens.touchTarget,
          '&.Mui-selected, &.Mui-selected:hover': { backgroundColor: color.accent, color: color.chrome },
        },
      },
    },
    MuiPaginationItem: {
      styleOverrides: {
        root: { minHeight: eoraTokens.touchTarget, minWidth: eoraTokens.touchTarget },
      },
    },
  },
});
