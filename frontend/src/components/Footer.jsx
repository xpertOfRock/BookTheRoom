import { Box, Container, Flex, Heading, HStack, Icon, Link, SimpleGrid, Stack, Text } from "@chakra-ui/react";
import { Link as RouterLink } from "react-router-dom";
import { FaHotel } from "react-icons/fa";

// Only routes that exist in the app (the old /about, /contact, /privacy links led to blank pages).
const COLUMNS = [
  {
    title: "Explore",
    links: [
      { to: "/hotels", label: "Hotels" },
      { to: "/apartments", label: "Apartments" },
      { to: "/apartments/create", label: "List your apartment" },
    ],
  },
  {
    title: "Help",
    links: [
      { to: "/faq", label: "FAQ" },
      { to: "/support", label: "Support" },
    ],
  },
  {
    title: "Account",
    links: [
      { to: "/profile", label: "My bookings" },
      { to: "/login", label: "Log in" },
      { to: "/register", label: "Sign up" },
    ],
  },
];

function Footer() {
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
              Book rooms in hotels and private apartments quickly and securely.
            </Text>
          </Stack>

          {COLUMNS.map((col) => (
            <Stack key={col.title} spacing={2}>
              <Heading size="xs" color="white" textTransform="uppercase" letterSpacing="wider" mb={1}>
                {col.title}
              </Heading>
              {col.links.map((l) => (
                <Link
                  key={l.to}
                  as={RouterLink}
                  to={l.to}
                  fontSize="sm"
                  _hover={{ color: "white", textDecoration: "none" }}
                >
                  {l.label}
                </Link>
              ))}
            </Stack>
          ))}
        </SimpleGrid>
      </Container>
      <Box borderTopWidth="1px" borderColor="whiteAlpha.200">
        <Container maxW="7xl" py={5} px={{ base: 4, md: 8 }}>
          <Text fontSize="sm" color="whiteAlpha.600">
            © {new Date().getFullYear()} BookTheRoom. All rights reserved.
          </Text>
        </Container>
      </Box>
    </Box>
  );
}

export default Footer;
