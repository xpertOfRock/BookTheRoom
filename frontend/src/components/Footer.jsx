import { Box, Container, Flex, Heading, HStack, Icon, Link, SimpleGrid, Stack, Text } from "@chakra-ui/react";
import { Link as RouterLink } from "react-router-dom";
import { FaHotel } from "react-icons/fa";
import { useTranslation } from "react-i18next";

// Only routes that exist in the app (the old /about, /contact, /privacy links led to blank pages).
const COLUMNS = [
  {
    title: "footer.explore",
    links: [
      { to: "/hotels", label: "nav.hotels" },
      { to: "/apartments", label: "nav.apartments" },
      { to: "/apartments/create", label: "footer.listYourApartment" },
    ],
  },
  {
    title: "footer.help",
    links: [
      { to: "/faq", label: "nav.faq" },
      { to: "/support", label: "nav.support" },
    ],
  },
  {
    title: "footer.account",
    links: [
      { to: "/profile", label: "footer.myBookings" },
      { to: "/login", label: "nav.login" },
      { to: "/register", label: "nav.signup" },
    ],
  },
];

function Footer() {
  const { t } = useTranslation();
  return (
    <Box bg="brand.900" color="whiteAlpha.800" mt={16}>
      <Container maxW="7xl" py={12} px={{ base: 4, md: 8 }}>
        <SimpleGrid columns={{ base: 1, sm: 2, md: 4 }} spacing={10}>
          <Stack spacing={3}>
            <HStack spacing={2} color="white">
              <Flex boxSize={8} borderRadius="lg" bg="accent.500" align="center" justify="center">
                <Icon as={FaHotel} boxSize={4} />
              </Flex>
              <Text fontWeight="extrabold" fontSize="lg">
                BookTheRoom
              </Text>
            </HStack>
            <Text fontSize="sm" maxW="240px">
              {t("footer.tagline")}
            </Text>
          </Stack>

          {COLUMNS.map((col) => (
            <Stack key={col.title} spacing={2}>
              <Heading size="xs" color="white" textTransform="uppercase" letterSpacing="wider" mb={1}>
                {t(col.title)}
              </Heading>
              {col.links.map((l) => (
                <Link
                  key={l.to}
                  as={RouterLink}
                  to={l.to}
                  fontSize="sm"
                  _hover={{ color: "white", textDecoration: "none" }}
                >
                  {t(l.label)}
                </Link>
              ))}
            </Stack>
          ))}
        </SimpleGrid>
      </Container>
      <Box borderTopWidth="1px" borderColor="whiteAlpha.200">
        <Container maxW="7xl" py={5} px={{ base: 4, md: 8 }}>
          <Text fontSize="sm" color="whiteAlpha.600">
            {t("footer.rights", { year: new Date().getFullYear() })}
          </Text>
        </Container>
      </Box>
    </Box>
  );
}

export default Footer;
