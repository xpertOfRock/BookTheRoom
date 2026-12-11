import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { Link as RouterLink, useLocation } from "react-router-dom";
import {
  Badge,
  Box,
  Button,
  Flex,
  HStack,
  Icon,
  IconButton,
  Image,
  Input,
  LinkBox,
  LinkOverlay,
  Popover,
  PopoverArrow,
  PopoverBody,
  PopoverContent,
  PopoverHeader,
  PopoverTrigger,
  Spacer,
  Stack,
  Text,
  Textarea,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { keyframes } from "@emotion/react";
import { FaCalendarAlt, FaHotel, FaKey, FaPaperPlane, FaRedo, FaRobot, FaTimes } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { ASSISTANT_OPEN_EVENT, askAssistant, getOperatorKey, isAssistantAvailable, setOperatorKey } from "../../services/assistant";
import { currentLocale } from "../../i18n";
import { AUTH_SESSION_EVENT, getAuthSession, isAdmin } from "../../services/auth";

const STORAGE_KEY = "assistant-chat";
const DATES_KEY = "assistant-dates";
// The login session the saved conversation belongs to: after logging in or out it is not shown again.
const SESSION_KEY = "assistant-session";
const NO_DATES = { checkIn: "", checkOut: "" };
const MAX_LENGTH = 1000;
const MAX_INPUT_HEIGHT = 120;
const IDEAS_SHOWN = 4;
// Wishes, not ready-made searches: the dates come from the date fields, the details from the conversation.
const EXAMPLES = ["warm", "city", "mountains", "romantic", "unusual", "family", "sea", "winter", "budget", "spa", "pets", "refund"];
const FOLLOW_UPS = ["cheaper", "other", "more"];

// The conversation and the dates survive a page reload, but not closing the tab.
const loadJson = (key, fallback, isValid) => {
  try {
    const saved = JSON.parse(sessionStorage.getItem(key));
    return isValid(saved) ? saved : fallback;
  } catch {
    return fallback;
  }
};

const isSameSession = () => loadJson(SESSION_KEY, null, (v) => typeof v === "string") === getAuthSession();

const saveJson = (key, value) => {
  try {
    sessionStorage.setItem(key, JSON.stringify(value));
  } catch {
    // Private mode: the chat works, it is just not kept after a reload.
  }
};

// Dates are "YYYY-MM-DD" in the guest's own calendar, like the date fields show them.
const pad = (n) => String(n).padStart(2, "0");
const toIso = (date) => `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
const addDays = (iso, days) => {
  const [y, m, d] = iso.split("-").map(Number);
  return toIso(new Date(y, m - 1, d + days));
};
const nightsBetween = (from, to) => (from && to ? Math.round((Date.parse(to) - Date.parse(from)) / 86400000) : 0);

// From the coming Friday to Sunday; weeksAhead = 1 for the weekend after it.
const weekend = (weeksAhead) => {
  const today = new Date();
  const friday = addDays(toIso(today), ((5 - today.getDay() + 7) % 7) + 7 * weeksAhead);
  return { checkIn: friday, checkOut: addDays(friday, 2) };
};

const shortDate = (iso) => new Date(iso).toLocaleDateString(currentLocale(), { day: "numeric", month: "short", timeZone: "UTC" });

const pickIdeas = () => [...EXAMPLES].sort(() => Math.random() - 0.5).slice(0, IDEAS_SHOWN);

const bounce = keyframes`
  0%, 80%, 100% { transform: translateY(0); opacity: 0.4; }
  40% { transform: translateY(-4px); opacity: 1; }
`;

function AssistantAvatar() {
  return (
    <Flex w="28px" h="28px" borderRadius="full" bg="brand.600" color="white" align="center" justify="center" flexShrink={0} mt={1}>
      <Icon as={FaRobot} boxSize={3.5} />
    </Flex>
  );
}

function TypingIndicator({ label }) {
  return (
    <HStack align="flex-start" spacing={2} alignSelf="flex-start">
      <AssistantAvatar />
      <HStack bg="white" borderRadius="xl" px={4} py={3.5} spacing={1.5} boxShadow="sm" role="status" aria-label={label}>
        {[0, 1, 2].map((i) => (
          <Box key={i} w="7px" h="7px" borderRadius="full" bg="gray.400" animation={`${bounce} 1.2s ${i * 0.15}s infinite ease-in-out`} />
        ))}
      </HStack>
    </HStack>
  );
}

function RoomSuggestion({ room, onOpen }) {
  const { t } = useTranslation();
  return (
    <LinkBox borderWidth="1px" borderRadius="lg" overflow="hidden" bg="white" _hover={{ borderColor: "brand.400", boxShadow: "sm" }} _focusWithin={{ borderColor: "brand.400" }}>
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

/** Shown under the assistant's question about the dates; the chosen dates go with every later question. */
function DatesCard({ dates, onChange, onConfirm }) {
  const { t } = useTranslation();
  const today = toIso(new Date());
  const nights = nightsBetween(dates.checkIn, dates.checkOut);
  const invalid = Boolean(dates.checkIn && dates.checkOut) && nights <= 0;

  const setCheckIn = (checkIn) =>
    // A check-out that is no longer after the check-in moves with it: one night by default.
    onChange({ checkIn, checkOut: checkIn && (!dates.checkOut || dates.checkOut <= checkIn) ? addDays(checkIn, 1) : dates.checkOut });

  return (
    <Box ml="36px" p={3} bg="white" borderWidth="1px" borderColor="brand.100" borderRadius="xl" boxShadow="sm">
      <HStack spacing={2}>
        <Icon as={FaCalendarAlt} color="brand.500" flexShrink={0} aria-hidden />
        <Input type="date" size="sm" borderRadius="md" value={dates.checkIn} min={today} onChange={(e) => setCheckIn(e.target.value)} aria-label={t("assistant.dates.checkIn")} title={t("assistant.dates.checkIn")} />
        <Text color="gray.400">–</Text>
        <Input
          type="date"
          size="sm"
          borderRadius="md"
          value={dates.checkOut}
          min={dates.checkIn ? addDays(dates.checkIn, 1) : today}
          isInvalid={invalid}
          onChange={(e) => onChange({ ...dates, checkOut: e.target.value })}
          aria-label={t("assistant.dates.checkOut")}
          title={t("assistant.dates.checkOut")}
        />
        {(dates.checkIn || dates.checkOut) && (
          <IconButton aria-label={t("assistant.dates.clear")} title={t("assistant.dates.clear")} icon={<FaTimes />} size="xs" variant="ghost" onClick={() => onChange({ checkIn: "", checkOut: "" })} />
        )}
      </HStack>
      <HStack mt={1} spacing={1} minH="24px">
        <Text fontSize="xs" color={invalid ? "red.500" : "gray.500"}>
          {invalid ? t("assistant.dates.invalid") : nights > 0 ? t("rooms.nights", { count: nights }) : t("assistant.dates.none")}
        </Text>
        <Spacer />
        <Button size="xs" variant="ghost" colorScheme="brand" onClick={() => onChange(weekend(0))}>
          {t("assistant.dates.thisWeekend")}
        </Button>
        <Button size="xs" variant="ghost" colorScheme="brand" onClick={() => onChange(weekend(1))}>
          {t("assistant.dates.nextWeekend")}
        </Button>
      </HStack>
      <Button mt={2} size="sm" w="100%" colorScheme="brand" isDisabled={nights <= 0} onClick={onConfirm}>
        {t("assistant.dates.confirm")}
      </Button>
    </Box>
  );
}

/** For administrators only; hiding it is for convenience: the server checks the key itself. */
function OperatorKeyButton({ isOn, onChange }) {
  const { t } = useTranslation();
  const [key, setKey] = useState("");

  return (
    <Popover placement="bottom-end" onClose={() => setKey("")}>
      {({ onClose }) => (
        <>
          <PopoverTrigger>
            <IconButton aria-label={t("assistant.operator.button")} title={t("assistant.operator.button")} icon={<FaKey />} size="sm" variant="ghost" color={isOn ? "yellow.300" : "whiteAlpha.700"} _hover={{ bg: "whiteAlpha.200" }} />
          </PopoverTrigger>
          <PopoverContent color="gray.800" w="280px">
            <PopoverArrow />
            <PopoverHeader fontWeight="semibold" fontSize="sm">
              {t("assistant.operator.title")}
            </PopoverHeader>
            <PopoverBody>
              <Text fontSize="xs" color="gray.500" mb={2}>
                {t("assistant.operator.hint")}
              </Text>
              {isOn ? (
                <Button size="sm" w="100%" onClick={() => { onChange(""); onClose(); }}>
                  {t("assistant.operator.off")}
                </Button>
              ) : (
                <HStack
                  as="form"
                  onSubmit={(e) => {
                    e.preventDefault();
                    if (!key.trim()) return;
                    onChange(key.trim());
                    onClose();
                  }}
                >
                  <Input type="password" size="sm" value={key} onChange={(e) => setKey(e.target.value)} placeholder={t("assistant.operator.placeholder")} autoComplete="off" />
                  <Button type="submit" size="sm" colorScheme="brand" isDisabled={!key.trim()}>
                    {t("assistant.operator.on")}
                  </Button>
                </HStack>
              )}
            </PopoverBody>
          </PopoverContent>
        </>
      )}
    </Popover>
  );
}

/** Floating chat with the AI assistant, on every page except the admin panel. */
function AssistantWidget() {
  const { t } = useTranslation();
  const { pathname } = useLocation();
  const [available, setAvailable] = useState(false);
  const [open, setOpen] = useState(false);
  // { role, text, signature?, rooms?, dates? }: the server signs its answers, so a changed one is not accepted.
  const [messages, setMessages] = useState(() => (isSameSession() ? loadJson(STORAGE_KEY, [], Array.isArray) : []));
  const [dates, setDates] = useState(() =>
    isSameSession() ? loadJson(DATES_KEY, NO_DATES, (d) => d && typeof d.checkIn === "string" && typeof d.checkOut === "string") : NO_DATES
  );
  const [ideas, setIdeas] = useState(pickIdeas);
  const [operator, setOperator] = useState(() => Boolean(getOperatorKey()));
  const [draft, setDraft] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const request = useRef(null);
  const listEnd = useRef(null);
  const lastQuestion = useRef(null);
  const input = useRef(null);
  // Read on every render: the widget re-renders on navigation, and logging in or out ends with one.
  const admin = isAdmin();

  useEffect(() => {
    isAssistantAvailable().then(setAvailable);
    return () => request.current?.abort();
  }, []);

  useEffect(() => {
    saveJson(STORAGE_KEY, messages);
    saveJson(SESSION_KEY, getAuthSession());
  }, [messages]);
  useEffect(() => saveJson(DATES_KEY, dates), [dates]);

  // Logging in or out, here or in another tab, starts a new conversation, even for the same account.
  useEffect(() => {
    let known = getAuthSession();
    const check = () => {
      const current = getAuthSession();
      if (current === known) return;
      known = current;
      request.current?.abort();
      setBusy(false);
      setError("");
      setDraft("");
      setMessages([]);
      setDates(NO_DATES);
      setIdeas(pickIdeas());
      setOperatorKey("");
      setOperator(false);
    };
    window.addEventListener(AUTH_SESSION_EVENT, check);
    window.addEventListener("storage", check);
    window.addEventListener("focus", check);
    return () => {
      window.removeEventListener(AUTH_SESSION_EVENT, check);
      window.removeEventListener("storage", check);
      window.removeEventListener("focus", check);
    };
  }, []);

  // The operator mode is offered to administrators only. After logging out the key is forgotten,
  // so that it isn't sent from a tab where nobody can see or switch it off.
  useEffect(() => {
    if (admin || !getOperatorKey()) return;
    setOperatorKey("");
    setOperator(false);
  }, [admin]);

  useEffect(() => {
    if (!open) return;
    // A finished answer is read from its beginning: the cards under it may be taller than the window.
    const answered = !busy && !error && messages[messages.length - 1]?.role === "assistant";
    if (answered) lastQuestion.current?.scrollIntoView({ block: "start" });
    else listEnd.current?.scrollIntoView({ block: "end" });
  }, [open, messages, busy, error]);

  // The message box grows with the text, up to a few lines.
  useLayoutEffect(() => {
    const box = input.current;
    if (!box) return;
    box.style.height = "auto";
    box.style.height = `${Math.min(box.scrollHeight, MAX_INPUT_HEIGHT)}px`;
  }, [draft, open]);

  const send = useCallback(async (history) => {
    setMessages(history);
    setError("");
    setBusy(true);
    request.current = new AbortController();
    // The dates go with the question they were chosen for, so "Try again" repeats exactly the same request.
    const question = history[history.length - 1];
    const answer = await askAssistant(
      history.map(({ role, text, signature }) => ({ role, text, signature })),
      question?.dates ?? null,
      request.current.signal
    );
    if (answer.cancelled) return;
    setBusy(false);
    if (answer.ok) {
      setOperator(answer.isOperator);
      setMessages([...history, { role: "assistant", text: answer.text, signature: answer.signature, rooms: answer.rooms, askDates: answer.askDates }]);
    } else {
      if (answer.wrongKey) {
        setOperatorKey("");
        setOperator(false);
      }
      setError(answer.message);
    }
  }, []);

  const nights = nightsBetween(dates.checkIn, dates.checkOut);
  const chosenDates = nights > 0 ? { checkIn: dates.checkIn, checkOut: dates.checkOut } : null;

  const ask = (text) => {
    const question = text.trim();
    if (!question || busy) return;
    setDraft("");
    // After a failed request the last question has no answer: the new one is added to it.
    send([...messages, { role: "user", text: question, dates: chosenDates }]);
    input.current?.focus();
  };

  // The chosen dates answer the assistant's question, as if the guest had typed them.
  const confirmDates = () => {
    if (!chosenDates || busy) return;
    send([...messages, { role: "user", text: `${shortDate(chosenDates.checkIn)} – ${shortDate(chosenDates.checkOut)}`, dates: chosenDates, fromDateFields: true }]);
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
    setIdeas(pickIdeas());
  };


  const changeOperatorKey = (key) => {
    setOperatorKey(key);
    setOperator(Boolean(key));
    setError("");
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

  const last = messages[messages.length - 1];
  const showFollowUps = !busy && !error && last?.role === "assistant" && last.rooms?.length > 0;
  const askingDates = !busy && last?.role === "assistant" && last.askDates;

  return (
    <Flex
      role="dialog"
      aria-label={t("assistant.dialog")}
      direction="column"
      position="fixed"
      zIndex="popover"
      right={{ base: 0, md: 6 }}
      bottom={{ base: 0, md: 6 }}
      w={{ base: "100%", md: "420px" }}
      h={{ base: "100dvh", md: "min(680px, calc(100dvh - 110px))" }}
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
            <HStack spacing={2}>
              <Text fontWeight="bold" lineHeight="short">
                {t("assistant.title")}
              </Text>
              {operator && (
                <Badge colorScheme="yellow" fontSize="0.6rem">
                  {t("assistant.operator.badge")}
                </Badge>
              )}
            </HStack>
            <Text fontSize="xs" color="whiteAlpha.800">
              {t("assistant.disclaimer")}
            </Text>
          </Box>
        </HStack>
        <HStack spacing={1}>
          {admin && <OperatorKeyButton isOn={operator} onChange={changeOperatorKey} />}
          {messages.length > 0 && <IconButton aria-label={t("assistant.newConversation")} title={t("assistant.newConversation")} icon={<FaRedo />} size="sm" variant="ghost" color="white" _hover={{ bg: "whiteAlpha.200" }} onClick={clear} />}
          <IconButton aria-label={t("assistant.close")} title={t("assistant.close")} icon={<FaTimes />} size="sm" variant="ghost" color="white" _hover={{ bg: "whiteAlpha.200" }} onClick={() => setOpen(false)} />
        </HStack>
      </HStack>

      <Stack flex="1" overflowY="auto" p={4} spacing={3} aria-live="polite">
        <HStack align="flex-start" spacing={2} alignSelf="flex-start" maxW="92%">
          <AssistantAvatar />
          <Box bg="white" borderRadius="xl" borderTopLeftRadius="sm" px={4} py={3} fontSize="sm" boxShadow="sm">
            {t("assistant.greeting")}
          </Box>
        </HStack>

        {messages.length === 0 && (
          <Box pl="36px">
            <Text fontSize="xs" color="gray.500" mb={2}>
              {t("assistant.ideas")}
            </Text>
            <Wrap spacing={2}>
              {ideas.map((idea) => (
                <WrapItem key={idea}>
                  <Button size="sm" variant="outline" bg="white" borderRadius="full" h="auto" py={1.5} whiteSpace="normal" textAlign="left" fontWeight="medium" onClick={() => ask(t(`assistant.examples.${idea}`))}>
                    {t(`assistant.examples.${idea}`)}
                  </Button>
                </WrapItem>
              ))}
            </Wrap>
          </Box>
        )}

        {messages.map((message, index) =>
          message.role === "user" ? (
            <Stack key={index} ref={index >= messages.length - 2 ? lastQuestion : undefined} spacing={1} alignSelf="flex-end" align="flex-end" maxW="85%">
              <Box bg="brand.600" color="white" borderRadius="xl" borderTopRightRadius="sm" px={4} py={2.5} fontSize="sm" whiteSpace="pre-wrap" wordBreak="break-word">
                {message.text}
              </Box>
              {message.dates && !message.fromDateFields && (
                <HStack spacing={1} fontSize="xs" color="gray.500">
                  <Icon as={FaCalendarAlt} boxSize={3} />
                  <Text>
                    {shortDate(message.dates.checkIn)} – {shortDate(message.dates.checkOut)}
                  </Text>
                </HStack>
              )}
            </Stack>
          ) : (
            <HStack key={index} align="flex-start" spacing={2} alignSelf="flex-start" w="100%">
              <AssistantAvatar />
              <Stack spacing={2} flex="1" minW={0}>
                <Box bg="white" borderRadius="xl" borderTopLeftRadius="sm" px={4} py={3} fontSize="sm" whiteSpace="pre-wrap" wordBreak="break-word" boxShadow="sm" alignSelf="flex-start">
                  {message.text}
                </Box>
                {message.rooms?.map((room) => (
                  // On a phone the chat covers the page, so it closes when a room is opened.
                  <RoomSuggestion key={`${room.hotelId}-${room.roomNumber}`} room={room} onOpen={() => window.innerWidth < 768 && setOpen(false)} />
                ))}
              </Stack>
            </HStack>
          )
        )}

        {askingDates && <DatesCard dates={dates} onChange={setDates} onConfirm={confirmDates} />}

        {showFollowUps && (
          <Wrap spacing={2} pl="36px">
            {FOLLOW_UPS.map((followUp) => (
              <WrapItem key={followUp}>
                <Button size="xs" variant="outline" bg="white" borderRadius="full" onClick={() => ask(t(`assistant.followUps.${followUp}`))}>
                  {t(`assistant.followUps.${followUp}`)}
                </Button>
              </WrapItem>
            ))}
          </Wrap>
        )}

        {busy && <TypingIndicator label={t("assistant.thinking")} />}
        {error && (
          <Box fontSize="sm" color="red.700" bg="red.50" borderWidth="1px" borderColor="red.100" borderRadius="lg" px={3} py={2}>
            <Text>{error}</Text>
            {messages[messages.length - 1]?.role === "user" && (
              <Button size="sm" variant="link" colorScheme="red" mt={1} leftIcon={<FaRedo />} onClick={() => send(messages)}>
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
          rows={1}
          minH="40px"
          resize="none"
          overflowY="auto"
          borderRadius="xl"
          fontSize="sm"
          placeholder={t("assistant.placeholder")}
          aria-label={t("assistant.question")}
        />
        <IconButton type="submit" borderRadius="full" colorScheme="brand" aria-label={t("common.send")} icon={<FaPaperPlane />} isDisabled={!draft.trim() || busy} />
      </HStack>
    </Flex>
  );
}

export default AssistantWidget;
