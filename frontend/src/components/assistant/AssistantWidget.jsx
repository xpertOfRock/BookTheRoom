import { useCallback, useEffect, useRef, useState } from "react";
import { Link as RouterLink, useLocation } from "react-router-dom";
import {
  Box,
  Button,
  Flex,
  HStack,
  Icon,
  IconButton,
  Image,
  LinkBox,
  LinkOverlay,
  Spinner,
  Stack,
  Text,
  Textarea,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaHotel, FaPaperPlane, FaRedo, FaRobot, FaTimes } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { ASSISTANT_OPEN_EVENT, askAssistant, isAssistantAvailable } from "../../services/assistant";
import { currentLocale } from "../../i18n";

const STORAGE_KEY = "assistant-chat";
const MAX_LENGTH = 1000;
const EXAMPLES = ["assistant.examples.sea", "assistant.examples.sweden", "assistant.examples.refund"];

// The conversation survives a page reload, but not closing the tab.
const load = () => {
  try {
    const saved = JSON.parse(sessionStorage.getItem(STORAGE_KEY));
    return Array.isArray(saved) ? saved : [];
  } catch {
    return [];
  }
};

const shortDate = (iso) => new Date(iso).toLocaleDateString(currentLocale(), { day: "numeric", month: "short", timeZone: "UTC" });

function RoomSuggestion({ room, onOpen }) {
  const { t } = useTranslation();
  return (
    <LinkBox borderWidth="1px" borderRadius="lg" overflow="hidden" bg="white" _hover={{ borderColor: "brand.400" }} _focusWithin={{ borderColor: "brand.400" }}>
      <Flex>
        <Image
          src={room.image}
          alt=""
          w="96px"
          minH="104px"
          objectFit="cover"
          flexShrink={0}
          fallback={
            <Flex w="96px" minH="104px" bg="brand.50" align="center" justify="center" flexShrink={0}>
              <Icon as={FaHotel} color="brand.400" boxSize={6} />
            </Flex>
          }
        />
        <Box p={3} minW={0}>
          <LinkOverlay
            as={RouterLink}
            to={`/hotels/${room.hotelId}/room/${room.roomNumber}`}
            state={{ checkIn: room.checkIn, checkOut: room.checkOut, hotel: room.hotelName }}
            onClick={onOpen}
            fontWeight="semibold"
            fontSize="sm"
          >
            {room.hotelName}
          </LinkOverlay>
          <Text fontSize="xs" color="gray.500">
            {t("assistant.card", { room: room.roomName, city: room.city, from: shortDate(room.checkIn), to: shortDate(room.checkOut) })}
          </Text>
          {room.reason && (
            <Text fontSize="xs" mt={1}>
              {room.reason}
            </Text>
          )}
          <Text fontSize="sm" mt={1}>
            <b>${room.total}</b>{" "}
            <Text as="span" color="gray.500" fontSize="xs">
              {t("assistant.forNights", { count: room.nights })}
            </Text>
          </Text>
        </Box>
      </Flex>
    </LinkBox>
  );
}

/** Floating chat with the AI assistant, on every page except the admin panel. */
function AssistantWidget() {
  const { t } = useTranslation();
  const { pathname } = useLocation();
  const [available, setAvailable] = useState(false);
  const [open, setOpen] = useState(false);
  const [messages, setMessages] = useState(load); // { role, text, rooms? }
  const [draft, setDraft] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const request = useRef(null);
  const listEnd = useRef(null);
  const lastQuestion = useRef(null);
  const input = useRef(null);

  useEffect(() => {
    isAssistantAvailable().then(setAvailable);
    return () => request.current?.abort();
  }, []);

  useEffect(() => {
    try {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(messages));
    } catch {
      // Private mode: the chat works, it is just not kept after a reload.
    }
  }, [messages]);

  useEffect(() => {
    if (!open) return;
    // A finished answer is read from its beginning: the cards under it may be taller than the window.
    const answered = !busy && !error && messages[messages.length - 1]?.role === "assistant";
    if (answered) lastQuestion.current?.scrollIntoView({ block: "start" });
    else listEnd.current?.scrollIntoView({ block: "end" });
  }, [open, messages, busy, error]);

  const send = useCallback(
    async (history) => {
      setMessages(history);
      setError("");
      setBusy(true);
      request.current = new AbortController();
      const answer = await askAssistant(history.map(({ role, text }) => ({ role, text })), request.current.signal);
      if (answer.cancelled) return;
      setBusy(false);
      if (answer.ok) setMessages([...history, { role: "assistant", text: answer.text, rooms: answer.rooms }]);
      else setError(answer.message);
    },
    []
  );

  const ask = (text) => {
    const question = text.trim();
    if (!question || busy) return;
    setDraft("");
    // After a failed request the last question has no answer: the new one is added to it.
    send([...messages, { role: "user", text: question }]);
  };

  useEffect(() => {
    const onOpen = (event) => {
      setOpen(true);
      if (event.detail) setDraft(String(event.detail));
      setTimeout(() => input.current?.focus(), 50);
    };
    window.addEventListener(ASSISTANT_OPEN_EVENT, onOpen);
    return () => window.removeEventListener(ASSISTANT_OPEN_EVENT, onOpen);
  }, []);

  const clear = () => {
    request.current?.abort();
    setBusy(false);
    setError("");
    setMessages([]);
  };

  if (!available || pathname.startsWith("/admin")) return null;

  if (!open) {
    return (
      <Button
        position="fixed"
        right={{ base: 4, md: 6 }}
        bottom={{ base: 4, md: 6 }}
        zIndex="popover"
        size="lg"
        borderRadius="full"
        boxShadow="xl"
        colorScheme="accent"
        leftIcon={<FaRobot />}
        onClick={() => {
          setOpen(true);
          setTimeout(() => input.current?.focus(), 50);
        }}
      >
        {t("assistant.open")}
      </Button>
    );
  }

  return (
    <Flex
      role="dialog"
      aria-label={t("assistant.dialog")}
      direction="column"
      position="fixed"
      zIndex="popover"
      right={{ base: 0, md: 6 }}
      bottom={{ base: 0, md: 6 }}
      w={{ base: "100%", md: "400px" }}
      h={{ base: "100dvh", md: "min(640px, calc(100dvh - 110px))" }}
      bg="gray.50"
      borderRadius={{ base: 0, md: "2xl" }}
      boxShadow="2xl"
      overflow="hidden"
      onKeyDown={(e) => e.key === "Escape" && setOpen(false)}
    >
      <HStack bg="brand.700" color="white" px={4} py={3} justify="space-between">
        <HStack spacing={3}>
          <Icon as={FaRobot} boxSize={5} />
          <Box>
            <Text fontWeight="bold" lineHeight="short">
              {t("assistant.title")}
            </Text>
            <Text fontSize="xs" color="whiteAlpha.800">
              {t("assistant.disclaimer")}
            </Text>
          </Box>
        </HStack>
        <HStack spacing={1}>
          {messages.length > 0 && <IconButton aria-label={t("assistant.newConversation")} title={t("assistant.newConversation")} icon={<FaRedo />} size="sm" variant="ghost" color="white" _hover={{ bg: "whiteAlpha.200" }} onClick={clear} />}
          <IconButton aria-label={t("assistant.close")} icon={<FaTimes />} size="sm" variant="ghost" color="white" _hover={{ bg: "whiteAlpha.200" }} onClick={() => setOpen(false)} />
        </HStack>
      </HStack>

      <Stack flex="1" overflowY="auto" p={4} spacing={3} aria-live="polite">
        <Box bg="white" borderRadius="xl" px={4} py={3} alignSelf="flex-start" maxW="90%" fontSize="sm" boxShadow="sm">
          {t("assistant.greeting")}
        </Box>

        {messages.length === 0 && (
          <Wrap spacing={2}>
            {EXAMPLES.map((example) => (
              <WrapItem key={example}>
                <Button size="sm" variant="outline" bg="white" h="auto" py={2} whiteSpace="normal" textAlign="left" fontWeight="medium" onClick={() => ask(t(example))}>
                  {t(example)}
                </Button>
              </WrapItem>
            ))}
          </Wrap>
        )}

        {messages.map((message, index) =>
          message.role === "user" ? (
            <Box key={index} ref={index >= messages.length - 2 ? lastQuestion : undefined} bg="brand.600" color="white" borderRadius="xl" px={4} py={2.5} alignSelf="flex-end" maxW="85%" fontSize="sm" whiteSpace="pre-wrap" wordBreak="break-word">
              {message.text}
            </Box>
          ) : (
            <Stack key={index} spacing={2} alignSelf="flex-start" w="95%">
              <Box bg="white" borderRadius="xl" px={4} py={3} fontSize="sm" whiteSpace="pre-wrap" wordBreak="break-word" boxShadow="sm" alignSelf="flex-start">
                {message.text}
              </Box>
              {message.rooms?.map((room) => (
                // On a phone the chat covers the page, so it closes when a room is opened.
                <RoomSuggestion key={`${room.hotelId}-${room.roomNumber}`} room={room} onOpen={() => window.innerWidth < 768 && setOpen(false)} />
              ))}
            </Stack>
          )
        )}

        {busy && (
          <HStack color="gray.500" fontSize="sm">
            <Spinner size="sm" />
            <Text>{t("assistant.thinking")}</Text>
          </HStack>
        )}
        {error && (
          <Box fontSize="sm" color="red.600">
            <Text>{error}</Text>
            {messages[messages.length - 1]?.role === "user" && (
              <Button size="sm" variant="link" mt={1} onClick={() => send(messages)}>
                {t("common.tryAgain")}
              </Button>
            )}
          </Box>
        )}
        <Box ref={listEnd} />
      </Stack>

      <HStack
        as="form"
        p={3}
        bg="white"
        borderTopWidth="1px"
        align="flex-end"
        onSubmit={(e) => {
          e.preventDefault();
          ask(draft);
        }}
      >
        <Textarea
          ref={input}
          value={draft}
          onChange={(e) => setDraft(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === "Enter" && !e.shiftKey) {
              e.preventDefault();
              ask(draft);
            }
          }}
          maxLength={MAX_LENGTH}
          rows={2}
          resize="none"
          fontSize="sm"
          placeholder={t("assistant.placeholder")}
          aria-label={t("assistant.question")}
        />
        <IconButton type="submit" aria-label={t("common.send")} icon={<FaPaperPlane />} isDisabled={!draft.trim() || busy} />
      </HStack>
    </Flex>
  );
}

export default AssistantWidget;
