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
import EmptyState from "./ui/EmptyState";

// Answers describe how the site actually works (card payments via Braintree, chat with hosts, OTP reset).
const FAQS = [
  {
    topic: "Booking",
    question: "How do I book a hotel room?",
    answer:
      "Open a hotel, choose your dates in “Available rooms”, pick a room and press “Book this room”. On the next step enter your details, add meals or minibar if you like, and pay by card.",
  },
  {
    topic: "Booking",
    question: "How do apartments work?",
    answer:
      "Apartments are listed by private hosts. Use “Message the host” on the apartment page to agree on dates and details directly in the chat.",
  },
  {
    topic: "Booking",
    question: "Where can I see my bookings?",
    answer: "In your profile, on the “Bookings” tab. Each booking shows its dates, status and price.",
  },
  {
    topic: "Payments",
    question: "Which payment methods are accepted?",
    answer:
      "Bank cards (Visa, Mastercard and other major cards). Payments are processed by Braintree; we never see or store your card details.",
  },
  {
    topic: "Payments",
    question: "The page said “We’re confirming your payment”. What does it mean?",
    answer:
      "The bank didn’t answer in time, so the payment status is unknown for a moment. Don’t pay again: within about 15–20 minutes the booking is either confirmed or released, and you get an e-mail either way.",
  },
  {
    topic: "Payments",
    question: "Can I cancel and get a refund?",
    answer:
      "Refunds are available if you cancel at least 3 days before the check-in date. Contact support with your order number to start a refund.",
  },
  {
    topic: "Account",
    question: "I forgot my password.",
    answer:
      "On the log in page press “Forgot password?”, enter your e-mail and type the 6-digit code we send you. Then choose a new password.",
  },
  {
    topic: "Account",
    question: "How do I list my own apartment?",
    answer: "Log in and press “List your apartment”. Listing is free; guests will contact you through the chat.",
  },
  {
    topic: "Account",
    question: "Is my personal data secure?",
    answer:
      "Yes. Connections are encrypted, passwords are stored only as hashes and card data never reaches our servers.",
  },
];

const TOPICS = ["All", ...new Set(FAQS.map((f) => f.topic))];

function FAQ() {
  const [query, setQuery] = useState("");
  const [topic, setTopic] = useState("All");

  const q = query.trim().toLowerCase();
  const visible = FAQS.filter(
    (f) => (topic === "All" || f.topic === topic) && (!q || `${f.question} ${f.answer}`.toLowerCase().includes(q))
  );

  return (
    <Container maxW="3xl" py={{ base: 8, md: 14 }}>
      <Stack spacing={2} textAlign="center" mb={8}>
        <Text color="accent.500" fontWeight="bold" textTransform="uppercase" fontSize="sm" letterSpacing="wider">
          Help center
        </Text>
        <Heading size="xl">Frequently asked questions</Heading>
      </Stack>

      <InputGroup size="lg" mb={4}>
        <InputLeftElement pointerEvents="none" color="gray.400">
          <FaSearch />
        </InputLeftElement>
        <Input value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Search questions" bg="white" boxShadow="card" border="none" />
      </InputGroup>

      <Wrap spacing={2} mb={6}>
        {TOPICS.map((t) => (
          <WrapItem key={t}>
            <Button size="sm" borderRadius="full" variant={topic === t ? "solid" : "outline"} onClick={() => setTopic(t)}>
              {t}
            </Button>
          </WrapItem>
        ))}
      </Wrap>

      {visible.length === 0 ? (
        <EmptyState
          title="No questions match"
          description="Try other words or ask our support team."
          actionLabel="Clear search"
          onAction={() => {
            setQuery("");
            setTopic("All");
          }}
        />
      ) : (
        <Accordion allowToggle defaultIndex={q ? [0] : undefined} key={`${topic}-${q}`}>
          <Stack spacing={3}>
            {visible.map((f) => (
              <AccordionItem key={f.question} border="none" bg="white" borderRadius="xl" boxShadow="card" overflow="hidden">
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
          <Text fontWeight="bold">Didn’t find an answer?</Text>
          <Text color="gray.600" fontSize="sm">
            Our support team will help you.
          </Text>
        </Box>
        <Button as={RouterLink} to="/support">
          Contact support
        </Button>
      </Flex>
    </Container>
  );
}

export default FAQ;
