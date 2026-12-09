import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Container, Flex, Heading, Icon, SimpleGrid, Stack, Text } from "@chakra-ui/react";
import { useEffect, useState } from "react";
import { FaCreditCard, FaEnvelope, FaKey, FaQuestionCircle, FaRobot, FaSuitcase, FaUndo } from "react-icons/fa";
import { isAssistantAvailable, openAssistant } from "../services/assistant";
import { useTranslation } from "react-i18next";

const SUPPORT_EMAIL = "booktheroomhelp@gmail.com";

// There is no support-ticket API, so topics open the user's mail app with a ready subject line.
const mailto = (subject) => `mailto:${SUPPORT_EMAIL}?subject=${encodeURIComponent(subject)}`;

// The texts are in the "support.topics.<key>" section of the translations; "subject" is the e-mail subject.
const TOPICS = [
  { key: "refund", icon: FaUndo, mail: true },
  { key: "payment", icon: FaCreditCard, mail: true },
  { key: "login", icon: FaKey, to: "/forgot-password" },
  { key: "bookings", icon: FaSuitcase, to: "/profile?tab=bookings" },
];

function Support() {
  const { t } = useTranslation();
  const [hasAssistant, setHasAssistant] = useState(false);

  useEffect(() => {
    isAssistantAvailable().then(setHasAssistant);
  }, []);

  return (
    <Container maxW="5xl" py={{ base: 8, md: 14 }}>
      <Stack spacing={2} textAlign="center" mb={10}>
        <Text color="accent.500" fontWeight="bold" textTransform="uppercase" fontSize="sm" letterSpacing="wider">
          {t("nav.support")}
        </Text>
        <Heading size="xl">{t("support.title")}</Heading>
        <Text color="gray.500">{t("support.subtitle")}</Text>
        {hasAssistant && (
          <Button alignSelf="center" mt={2} leftIcon={<FaRobot />} colorScheme="accent" onClick={() => openAssistant()}>
            {t("assistant.open")}
          </Button>
        )}
      </Stack>

      <SimpleGrid columns={{ base: 1, md: 2 }} spacing={5}>
        {TOPICS.map((topic) => (
          <Flex key={topic.key} direction="column" bg="white" borderRadius="card" boxShadow="card" p={6} gap={3}>
            <Flex boxSize={11} borderRadius="lg" bg="brand.50" color="brand.600" align="center" justify="center">
              <Icon as={topic.icon} boxSize={5} />
            </Flex>
            <Heading size="sm">{t(`support.topics.${topic.key}.title`)}</Heading>
            <Text color="gray.600" fontSize="sm" flex="1">
              {t(`support.topics.${topic.key}.text`)}
            </Text>
            {topic.to ? (
              <Button as={RouterLink} to={topic.to} variant="outline" alignSelf="flex-start" size="sm">
                {t(`support.topics.${topic.key}.action`)}
              </Button>
            ) : (
              <Button as="a" href={mailto(t(`support.topics.${topic.key}.subject`))} variant="outline" alignSelf="flex-start" size="sm">
                {t(`support.topics.${topic.key}.action`)}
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
          <Heading size="md">{t("support.writeToUs")}</Heading>
          <Text color="whiteAlpha.800" mt={1}>
            {SUPPORT_EMAIL}
          </Text>
        </Box>
        <Stack direction={{ base: "column", sm: "row" }} spacing={3}>
          <Button as="a" href={mailto(t("support.questionSubject"))} leftIcon={<FaEnvelope />} bg="white" color="brand.700" _hover={{ bg: "whiteAlpha.900" }}>
            {t("support.email")}
          </Button>
          <Button as={RouterLink} to="/faq" leftIcon={<FaQuestionCircle />} variant="outline" color="white" _hover={{ bg: "whiteAlpha.200" }}>
            {t("support.readFaq")}
          </Button>
        </Stack>
      </Flex>
    </Container>
  );
}

export default Support;
