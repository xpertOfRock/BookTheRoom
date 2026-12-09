import { useState } from "react";
import { Link as RouterLink } from "react-router-dom";
import {
  Accordion,
  AccordionButton,
  AccordionIcon,
  AccordionItem,
  AccordionPanel,
  Box,
  Button,
  Container,
  Flex,
  Heading,
  Input,
  InputGroup,
  InputLeftElement,
  Stack,
  Text,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaSearch } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import EmptyState from "./ui/EmptyState";

// Answers describe how the site actually works (card payments via Braintree, chat with hosts, OTP reset).
// The texts are in the "faq" section of the translations: faq.items.<id>.question / .answer.
const FAQS = [
  { id: "bookRoom", topic: "booking" },
  { id: "apartments", topic: "booking" },
  { id: "myBookings", topic: "booking" },
  { id: "methods", topic: "payments" },
  { id: "confirming", topic: "payments" },
  { id: "refund", topic: "payments" },
  { id: "password", topic: "account" },
  { id: "listApartment", topic: "account" },
  { id: "data", topic: "account" },
];

const TOPICS = ["all", ...new Set(FAQS.map((f) => f.topic))];

function FAQ() {
  const { t } = useTranslation();
  const [query, setQuery] = useState("");
  const [topic, setTopic] = useState("all");

  const q = query.trim().toLowerCase();
  const items = FAQS.map((f) => ({ ...f, question: t(`faq.items.${f.id}.question`), answer: t(`faq.items.${f.id}.answer`) }));
  const visible = items.filter(
    (f) => (topic === "all" || f.topic === topic) && (!q || `${f.question} ${f.answer}`.toLowerCase().includes(q))
  );

  return (
    <Container maxW="3xl" py={{ base: 8, md: 14 }}>
      <Stack spacing={2} textAlign="center" mb={8}>
        <Text color="accent.500" fontWeight="bold" textTransform="uppercase" fontSize="sm" letterSpacing="wider">
          {t("faq.helpCenter")}
        </Text>
        <Heading size="xl">{t("faq.title")}</Heading>
      </Stack>

      <InputGroup size="lg" mb={4}>
        <InputLeftElement pointerEvents="none" color="gray.400">
          <FaSearch />
        </InputLeftElement>
        <Input value={query} onChange={(e) => setQuery(e.target.value)} placeholder={t("faq.search")} bg="white" boxShadow="card" border="none" />
      </InputGroup>

      <Wrap spacing={2} mb={6}>
        {TOPICS.map((key) => (
          <WrapItem key={key}>
            <Button size="sm" borderRadius="full" variant={topic === key ? "solid" : "outline"} onClick={() => setTopic(key)}>
              {t(`faq.topics.${key}`)}
            </Button>
          </WrapItem>
        ))}
      </Wrap>

      {visible.length === 0 ? (
        <EmptyState
          title={t("faq.noneMatch")}
          description={t("faq.noneMatchText")}
          actionLabel={t("listing.clearSearch")}
          onAction={() => {
            setQuery("");
            setTopic("all");
          }}
        />
      ) : (
        <Accordion allowToggle defaultIndex={q ? [0] : undefined} key={`${topic}-${q}`}>
          <Stack spacing={3}>
            {visible.map((f) => (
              <AccordionItem key={f.id} border="none" bg="white" borderRadius="xl" boxShadow="card" overflow="hidden">
                <AccordionButton py={4} px={5} _expanded={{ color: "brand.700" }}>
                  <Box flex="1" textAlign="left" fontWeight="semibold">
                    {f.question}
                  </Box>
                  <AccordionIcon />
                </AccordionButton>
                <AccordionPanel pb={5} px={5} color="gray.600">
                  {f.answer}
                </AccordionPanel>
              </AccordionItem>
            ))}
          </Stack>
        </Accordion>
      )}

      <Flex
        mt={10}
        p={6}
        borderRadius="2xl"
        bg="brand.50"
        direction={{ base: "column", sm: "row" }}
        align="center"
        justify="space-between"
        gap={4}
      >
        <Box>
          <Text fontWeight="bold">{t("faq.notFound")}</Text>
          <Text color="gray.600" fontSize="sm">
            {t("faq.supportWillHelp")}
          </Text>
        </Box>
        <Button as={RouterLink} to="/support">
          {t("checkout.contactSupport")}
        </Button>
      </Flex>
    </Container>
  );
}

export default FAQ;
