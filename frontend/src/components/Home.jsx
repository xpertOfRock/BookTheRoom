import { useState } from "react";
import { Link as RouterLink, useNavigate } from "react-router-dom";
import {
  Box,
  Button,
  ButtonGroup,
  Container,
  Flex,
  Heading,
  Icon,
  Image,
  Input,
  InputGroup,
  InputLeftElement,
  SimpleGrid,
  Stack,
  Text,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaSearch, FaHotel, FaHome, FaFilter, FaCreditCard, FaSmile, FaArrowRight } from "react-icons/fa";

const POPULAR_DESTINATIONS = ["Ukraine", "France", "Italy", "Japan", "Spain", "Norway"];

const FEATURES = [
  {
    image: "/images/easy-booking.webp",
    title: "Easy booking",
    text: "Find a hotel room or a private apartment and book it in a few clicks.",
  },
  {
    image: "/images/secure-payment.webp",
    title: "Secure payment",
    text: "Card payments are processed by Braintree. We never store your card details.",
  },
  {
    image: "/images/customer-support.webp",
    title: "24/7 support",
    text: "Questions about a booking? Our support team is here to help anytime.",
  },
];

const STEPS = [
  { icon: FaFilter, title: "Search", text: "Filter by country, price, hotel class and dates." },
  { icon: FaCreditCard, title: "Book", text: "Pick a room and pay securely online in minutes." },
  { icon: FaSmile, title: "Enjoy", text: "Get a confirmation e-mail and enjoy your stay." },
];

function HeroSearch() {
  const navigate = useNavigate();
  const [type, setType] = useState("hotels");
  const [query, setQuery] = useState("");

  const submit = (e) => {
    e.preventDefault();
    const params = query.trim() ? `?search=${encodeURIComponent(query.trim())}` : "";
    navigate(`/${type}${params}`);
  };

  return (
    <Box
      as="form"
      onSubmit={submit}
      bg="white"
      borderRadius="2xl"
      boxShadow="2xl"
      p={{ base: 3, md: 4 }}
      w="full"
      maxW="3xl"
    >
      <ButtonGroup size="sm" isAttached variant="outline" mb={3}>
        <Button
          leftIcon={<FaHotel />}
          variant={type === "hotels" ? "solid" : "outline"}
          onClick={() => setType("hotels")}
        >
          Hotels
        </Button>
        <Button
          leftIcon={<FaHome />}
          variant={type === "apartments" ? "solid" : "outline"}
          onClick={() => setType("apartments")}
        >
          Apartments
        </Button>
      </ButtonGroup>
      <Flex gap={3} direction={{ base: "column", sm: "row" }}>
        <InputGroup size="lg">
          <InputLeftElement pointerEvents="none" color="gray.400">
            <FaSearch />
          </InputLeftElement>
          <Input
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder={type === "hotels" ? "Where are you going? City, country or hotel" : "City or country"}
            bg="gray.50"
            border="none"
            aria-label="Destination"
          />
        </InputGroup>
        <Button type="submit" size="lg" colorScheme="accent" px={10} flexShrink={0}>
          Search
        </Button>
      </Flex>
    </Box>
  );
}

function Home() {
  return (
    <Box>
      {/* Hero */}
      <Box
        position="relative"
        overflow="hidden"
        bgGradient="linear(135deg, brand.900 0%, brand.700 55%, brand.500 100%)"
        color="white"
        pt={{ base: 16, md: 24 }}
        pb={{ base: 20, md: 28 }}
      >
        {/* Decorative glows */}
        <Box position="absolute" top="-120px" right="-80px" boxSize="420px" borderRadius="full" bg="accent.500" opacity={0.25} filter="blur(80px)" />
        <Box position="absolute" bottom="-160px" left="-120px" boxSize="420px" borderRadius="full" bg="brand.300" opacity={0.25} filter="blur(90px)" />

        <Container maxW="6xl" position="relative">
          <Stack spacing={6} align="center" textAlign="center">
            <Text
              px={3}
              py={1}
              borderRadius="full"
              bg="whiteAlpha.200"
              fontSize="sm"
              fontWeight="semibold"
            >
              Hotels & private apartments in one place
            </Text>
            <Heading as="h1" size={{ base: "2xl", md: "3xl" }} lineHeight="1.1" maxW="3xl">
              Find your next stay{" "}
              <Text as="span" color="accent.300">
                in minutes
              </Text>
            </Heading>
            <Text fontSize={{ base: "md", md: "xl" }} color="whiteAlpha.800" maxW="2xl">
              Compare hotels, chat with apartment owners and book securely online.
            </Text>

            <HeroSearch />

            <Wrap justify="center" spacing={2} pt={2}>
              <WrapItem>
                <Text color="whiteAlpha.700" fontSize="sm" py={1}>
                  Popular:
                </Text>
              </WrapItem>
              {POPULAR_DESTINATIONS.map((country) => (
                <WrapItem key={country}>
                  <Button
                    as={RouterLink}
                    to={`/hotels?country=${encodeURIComponent(country)}`}
                    size="xs"
                    borderRadius="full"
                    bg="whiteAlpha.200"
                    color="white"
                    _hover={{ bg: "whiteAlpha.300" }}
                  >
                    {country}
                  </Button>
                </WrapItem>
              ))}
            </Wrap>
          </Stack>
        </Container>
      </Box>

      {/* Browse */}
      <Container maxW="6xl" mt={{ base: -10, md: -14 }} position="relative">
        <SimpleGrid columns={{ base: 1, md: 2 }} spacing={6}>
          {[
            { to: "/hotels", icon: FaHotel, title: "Browse hotels", text: "Rooms with fixed prices, instant booking." },
            { to: "/apartments", icon: FaHome, title: "Browse apartments", text: "Private homes from hosts, chat before you book." },
          ].map((item) => (
            <Flex
              key={item.to}
              as={RouterLink}
              to={item.to}
              role="group"
              align="center"
              gap={4}
              p={6}
              bg="white"
              borderRadius="card"
              boxShadow="card"
              transition="all 0.2s"
              _hover={{ boxShadow: "cardHover", transform: "translateY(-3px)" }}
            >
              <Flex boxSize={14} borderRadius="xl" bg="brand.50" color="brand.600" align="center" justify="center" flexShrink={0}>
                <Icon as={item.icon} boxSize={6} />
              </Flex>
              <Box flex="1">
                <Heading size="md">{item.title}</Heading>
                <Text color="gray.500">{item.text}</Text>
              </Box>
              <Icon as={FaArrowRight} color="brand.500" transition="transform 0.2s" _groupHover={{ transform: "translateX(4px)" }} />
            </Flex>
          ))}
        </SimpleGrid>
      </Container>

      {/* Features */}
      <Container maxW="6xl" py={{ base: 16, md: 24 }}>
        <Stack spacing={2} textAlign="center" mb={12}>
          <Text color="accent.500" fontWeight="bold" textTransform="uppercase" fontSize="sm" letterSpacing="wider">
            Why BookTheRoom
          </Text>
          <Heading size="xl">Everything you need for a smooth trip</Heading>
        </Stack>
        <SimpleGrid columns={{ base: 1, md: 3 }} spacing={8}>
          {FEATURES.map((f) => (
            <Box
              key={f.title}
              role="group"
              bg="white"
              borderRadius="card"
              overflow="hidden"
              boxShadow="card"
              transition="all 0.2s"
              _hover={{ boxShadow: "cardHover", transform: "translateY(-4px)" }}
            >
              <Box h="180px" overflow="hidden">
                <Image
                  src={f.image}
                  alt={f.title}
                  w="full"
                  h="full"
                  objectFit="cover"
                  transition="transform 0.4s"
                  _groupHover={{ transform: "scale(1.05)" }}
                />
              </Box>
              <Box p={6}>
                <Heading size="md" mb={2}>
                  {f.title}
                </Heading>
                <Text color="gray.500">{f.text}</Text>
              </Box>
            </Box>
          ))}
        </SimpleGrid>
      </Container>

      {/* How it works */}
      <Box bg="white" py={{ base: 16, md: 20 }}>
        <Container maxW="5xl">
          <Heading size="xl" textAlign="center" mb={12}>
            How it works
          </Heading>
          <SimpleGrid columns={{ base: 1, md: 3 }} spacing={10}>
            {STEPS.map((step, i) => (
              <Stack key={step.title} align="center" textAlign="center" spacing={4}>
                <Box position="relative">
                  <Flex boxSize={16} borderRadius="2xl" bg="brand.600" color="white" align="center" justify="center" boxShadow="lg">
                    <Icon as={step.icon} boxSize={6} />
                  </Flex>
                  <Flex
                    position="absolute"
                    top={-2}
                    right={-2}
                    boxSize={6}
                    borderRadius="full"
                    bg="accent.500"
                    color="white"
                    fontSize="xs"
                    fontWeight="bold"
                    align="center"
                    justify="center"
                    borderWidth="2px"
                    borderColor="white"
                  >
                    {i + 1}
                  </Flex>
                </Box>
                <Heading size="md">{step.title}</Heading>
                <Text color="gray.500" maxW="260px">
                  {step.text}
                </Text>
              </Stack>
            ))}
          </SimpleGrid>
        </Container>
      </Box>

      {/* Host CTA */}
      <Container maxW="6xl" py={{ base: 16, md: 20 }}>
        <Flex
          direction={{ base: "column", md: "row" }}
          align="center"
          justify="space-between"
          gap={6}
          p={{ base: 8, md: 12 }}
          borderRadius="2xl"
          bgGradient="linear(to-r, accent.500, accent.400)"
          color="white"
          boxShadow="xl"
        >
          <Box>
            <Heading size="lg" mb={2}>
              Have an apartment to rent out?
            </Heading>
            <Text color="whiteAlpha.900">List it for free and talk to guests in the built-in chat.</Text>
          </Box>
          <Button
            as={RouterLink}
            to="/apartments/create"
            size="lg"
            bg="white"
            color="accent.600"
            _hover={{ bg: "whiteAlpha.900" }}
            rightIcon={<FaArrowRight />}
            flexShrink={0}
          >
            List your apartment
          </Button>
        </Flex>
      </Container>
    </Box>
  );
}

export default Home;
