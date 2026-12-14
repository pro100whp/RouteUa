import { createTheme, type CSSVariablesResolver, type MantineColorsTuple } from '@mantine/core';

// Дизайн-система RouteUA. Кольори мають сталий зміст:
//   індиго — дії й вибране, зелений — доставлено/гаразд, жовтий — ризик, ліфт, світло,
//   червоний — проблема, фіолетовий — лише ШІ, сірий — довідкове.
// Відтінок 6 у кожному кольорі достатньо темний для білого тексту на ньому (контраст ≥ 4,5).
const indigo: MantineColorsTuple = ['#eef1ff', '#dfe4ff', '#bcc6ff', '#98a6fb', '#7a8bf6', '#6075f0', '#4a62e8', '#3c52d0', '#3246b5', '#263898'];
const green: MantineColorsTuple = ['#eaf8ef', '#d3f0dd', '#a8e0bb', '#77cd96', '#4cba76', '#2aa45a', '#15803d', '#117035', '#0d5c2b', '#094820'];
const yellow: MantineColorsTuple = ['#fff7e3', '#ffedc2', '#fddc8c', '#f9c74f', '#efb023', '#d9930d', '#a85f06', '#8f5005', '#744104', '#5b3303'];
const red: MantineColorsTuple = ['#fef0ee', '#fddcd8', '#fab5ae', '#f58b81', '#ef665a', '#e54437', '#cf2f23', '#b2261b', '#931f16', '#751811'];
const violet: MantineColorsTuple = ['#f4efff', '#e6dcff', '#ccb8ff', '#b093fb', '#9a76f5', '#885fee', '#7446dc', '#6338c0', '#522da1', '#412482'];
const gray: MantineColorsTuple = ['#f7f8fa', '#eff1f4', '#e4e7ec', '#d5d9e0', '#bcc2cc', '#98a0ad', '#6b7380', '#4d5461', '#343a45', '#1d2129'];
const dark: MantineColorsTuple = ['#dde1e8', '#b6bcc8', '#8e96a5', '#5f6776', '#363b47', '#2b2f3a', '#222630', '#1a1d25', '#121419', '#0c0d11'];

export const theme = createTheme({
  primaryColor: 'indigo',
  primaryShade: 6,
  // teal, orange і blue — ті самі зелений, жовтий та індиго: у сталих кольорів не має бути «майже таких самих» двійників.
  colors: { indigo, green, teal: green, yellow, orange: yellow, blue: indigo, red, violet, gray, dark },
  fontFamily: "'Inter Variable', system-ui, sans-serif",
  fontFamilyMonospace: "'JetBrains Mono Variable', ui-monospace, monospace",
  headings: { fontWeight: '650', sizes: { h2: { fontSize: '1.375rem', lineHeight: '1.3' }, h3: { fontSize: '1.125rem' }, h5: { fontSize: '0.875rem' } } },
  defaultRadius: 'md',
  radius: { xs: '4px', sm: '6px', md: '8px', lg: '10px', xl: '32px' },
  cursorType: 'pointer',
  components: {
    Badge: { defaultProps: { variant: 'light', radius: 'sm' }, styles: { root: { textTransform: 'none', fontWeight: 550, letterSpacing: 0 } } },
    Card: { defaultProps: { withBorder: true, radius: 'lg' } },
    Paper: { defaultProps: { radius: 'lg' } },
    Modal: { defaultProps: { radius: 'lg', centered: true, overlayProps: { backgroundOpacity: 0.4 } }, styles: { title: { fontWeight: 650, fontSize: '1.0625rem' } } },
    Drawer: { defaultProps: { position: 'right', overlayProps: { backgroundOpacity: 0.3 } }, styles: { title: { fontWeight: 650, fontSize: '1.0625rem' } } },
    Menu: { defaultProps: { shadow: 'md', withinPortal: true } },
    Tooltip: { defaultProps: { withArrow: true, openDelay: 200 } },
    Alert: { defaultProps: { radius: 'lg' } },
    Table: { defaultProps: { fz: 'sm', verticalSpacing: 7 } },
    Progress: { defaultProps: { radius: 'xl' } },
    Tabs: { styles: { tab: { fontWeight: 500 } } },
  },
});

// Власні змінні: фон сторінки під картками, контрастніший другорядний текст, м'якші рамки.
export const cssVariables: CSSVariablesResolver = () => ({
  variables: {},
  light: {
    '--app-bg': '#f7f8fa',
    '--app-hatch': 'rgba(52, 58, 69, 0.16)',
    '--mantine-color-dimmed': '#5d6572',
    '--mantine-color-default-border': '#e1e4ea',
    '--mantine-color-placeholder': '#7c8492',
  },
  dark: {
    '--app-bg': '#121419',
    '--app-hatch': 'rgba(200, 208, 222, 0.16)',
    '--mantine-color-dimmed': '#9ba3b1',
    '--mantine-color-default-border': '#2f3440',
    '--mantine-color-placeholder': '#7d8594',
  },
});
