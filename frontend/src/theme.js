import { extendTheme } from "@chakra-ui/react";

// Brand palette: the original purple look of the app, slightly deeper and more saturated.
const brand = {
  50: "#f5f1ff",
  100: "#e8defe",
  200: "#d1bdfc",
  300: "#b597f6",
  400: "#9a72ec",
  500: "#7f54dc",
  600: "#6740bd",
  700: "#513298",
  800: "#3c2573",
  900: "#28194f",
};

// Warm accent taken from the original Tailwind palette (customGamma.pumpkinOrange #D67940).
const accent = {
  50: "#fdf4ee",
  100: "#fae2d1",
  200: "#f4c4a2",
  300: "#eca473",
  400: "#e28a52",
  500: "#d67940",
  600: "#b96232",
  700: "#924c27",
  800: "#6a381d",
  900: "#442413",
};

const theme = extendTheme({
  colors: {
    brand,
    accent,
    // Existing components use colorScheme="purple" and "indigo.*" tokens (indigo is not a
    // Chakra default color, so those tokens rendered nothing). Map both to the brand palette
    // so the whole app gets one consistent look without touching every component.
    purple: brand,
    indigo: brand,
  },
  fonts: {
    heading: `'Inter', system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif`,
    body: `'Inter', system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif`,
  },
  radii: {
    card: "16px",
  },
  shadows: {
    card: "0 1px 2px rgba(40, 25, 79, 0.06), 0 4px 16px rgba(40, 25, 79, 0.06)",
    cardHover: "0 8px 30px rgba(40, 25, 79, 0.16)",
    outline: "0 0 0 3px rgba(127, 84, 220, 0.45)",
  },
  styles: {
    global: {
      body: {
        bg: "gray.50",
        color: "gray.800",
      },
      "::selection": {
        bg: "brand.200",
      },
    },
  },
  components: {
    Button: {
      baseStyle: {
        borderRadius: "lg",
        fontWeight: "semibold",
      },
      defaultProps: {
        colorScheme: "brand",
      },
    },
    Input: { defaultProps: { focusBorderColor: "brand.500" } },
    NumberInput: { defaultProps: { focusBorderColor: "brand.500" } },
    Select: { defaultProps: { focusBorderColor: "brand.500" } },
    Textarea: { defaultProps: { focusBorderColor: "brand.500" } },
    Checkbox: { defaultProps: { colorScheme: "brand" } },
    Radio: { defaultProps: { colorScheme: "brand" } },
    Switch: { defaultProps: { colorScheme: "brand" } },
    Tabs: { defaultProps: { colorScheme: "brand" } },
    Tag: { defaultProps: { colorScheme: "brand" } },
    Heading: {
      baseStyle: {
        letterSpacing: "-0.02em",
      },
    },
  },
});

export default theme;
