import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Container, Flex, Heading, Icon, SimpleGrid, Stack, Text } from "@chakra-ui/react";
import { useEffect, useState } from "react";
import { FaCreditCard, FaEnvelope, FaKey, FaQuestionCircle, FaRobot, FaSuitcase, FaUndo } from "react-icons/fa";
import { isAssistantAvailable, openAssistant } from "../services/assistant";

const SUPPORT_EMAIL = "booktheroomhelp@gmail.com";

// There is no support-ticket API, so topics open the user's mail app with a ready subject line.
const mailto = (subject) => `mailto:${SUPPORT_EMAIL}?subject=${encodeURIComponent(subject)}`;

const TOPICS = [
  {
    icon: FaUndo,
    title: "Cancel a booking / refund",
    text: "Refunds are available if you cancel at least 3 days before check-in. Include your order number.",
    action: { label: "Request a refund", href: mailto("Refund request — order No. ") },
  },
  {
    icon: FaCreditCard,
    title: "Payment problem",
    text: "Charged but no booking, or the payment is still being confirmed after 20 minutes? Write to us with the date and amount.",
    action: { label: "Report a payment issue", href: mailto("Payment issue") },
  },
  {
    icon: FaKey,
    title: "Can’t log in",
    text: "Reset your password yourself with a one-time code sent to your e-mail.",
    action: { label: "Reset password", to: "/forgot-password" },
  },
  {
    icon: FaSuitcase,
    title: "My bookings",
    text: "Dates, status and price of every booking are in your profile.",
    action: { label: "Open my bookings", to: "/profile?tab=bookings" },
  },
];

function Support() {
  const [hasAssistant, setHasAssistant] = useState(false);

  useEffect(() => {
    isAssistantAvailable().then(setHasAssistant);
  }, []);

  return (
    <Container maxW="5xl" py={{ base: 8, md: 14 }}>
      <Stack spacing={2} textAlign="center" mb={10}>
        <Text color="accent.500" fontWeight="bold" textTransform="uppercase" fontSize="sm" letterSpacing="wider">
          Support
        </Text>
        <Heading size="xl">How can we help?</Heading>
        <Text color="gray.500">Pick a topic, or write to us directly.</Text>
        {hasAssistant && (
          <Button alignSelf="center" mt={2} leftIcon={<FaRobot />} colorScheme="accent" onClick={() => openAssistant()}>
            Ask the assistant
          </Button>
        )}
      </Stack>

      <SimpleGrid columns={{ base: 1, md: 2 }} spacing={5}>
        {TOPICS.map((t) => (
          <Flex key={t.title} direction="column" bg="white" borderRadius="card" boxShadow="card" p={6} gap={3}>
            <Flex boxSize={11} borderRadius="lg" bg="brand.50" color="brand.600" align="center" justify="center">
              <Icon as={t.icon} boxSize={5} />
            </Flex>
            <Heading size="sm">{t.title}</Heading>
            <Text color="gray.600" fontSize="sm" flex="1">
              {t.text}
            </Text>
            {t.action.to ? (
              <Button as={RouterLink} to={t.action.to} variant="outline" alignSelf="flex-start" size="sm">
                {t.action.label}
              </Button>
            ) : (
              <Button as="a" href={t.action.href} variant="outline" alignSelf="flex-start" size="sm">
                {t.action.label}
              </Button>
            )}
          </Flex>
        ))}
      </SimpleGrid>

      <Flex
        mt={10}
        p={{ base: 6, md: 8 }}
        borderRadius="2xl"
        bgGradient="linear(to-r, brand.700, brand.500)"
        color="white"
        direction={{ base: "column", md: "row" }}
        align={{ md: "center" }}
        justify="space-between"
        gap={5}
      >
        <Box>
          <Heading size="md">Write to us</Heading>
          <Text color="whiteAlpha.800" mt={1}>
            {SUPPORT_EMAIL}
          </Text>
        </Box>
        <Stack direction={{ base: "column", sm: "row" }} spacing={3}>
          <Button as="a" href={mailto("Question")} leftIcon={<FaEnvelope />} bg="white" color="brand.700" _hover={{ bg: "whiteAlpha.900" }}>
            E-mail support
          </Button>
          <Button as={RouterLink} to="/faq" leftIcon={<FaQuestionCircle />} variant="outline" color="white" _hover={{ bg: "whiteAlpha.200" }}>
            Read the FAQ
          </Button>
        </Stack>
      </Flex>
    </Container>
  );
}

export default Support;
