import { Fragment, useEffect, useMemo, useRef, useState } from "react";
import {
  Alert,
  AlertDescription,
  AlertIcon,
  Avatar,
  Box,
  Button,
  Circle,
  Divider,
  Drawer,
  DrawerBody,
  DrawerCloseButton,
  DrawerContent,
  DrawerHeader,
  DrawerOverlay,
  Flex,
  Heading,
  HStack,
  Icon,
  IconButton,
  Image,
  Skeleton,
  Stack,
  Text,
  Tooltip,
  useDisclosure,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { Link as RouterLink, useParams } from "react-router-dom";
import { HubConnectionBuilder } from "@microsoft/signalr";
import {
  FaArrowLeft,
  FaEnvelope,
  FaInfoCircle,
  FaInstagram,
  FaMapMarkerAlt,
  FaPhone,
  FaTelegramPlane,
} from "react-icons/fa";
import { fetchChatByApartmentId, fetchChatById, sendMessageWithFiles } from "../../services/chats";
import { fetchApartment } from "../../services/apartments";
import { getCurrentToken, getCurrentUserId, getUserById } from "../../services/auth";
import { useTranslation } from "react-i18next";
import { localizeAddress } from "../../i18n/names";
import i18n, { currentLocale } from "../../i18n";
import Message from "../../components/chat/Message";
import CreateMessageForm from "../../components/chat/CreateMessageForm";

const HUB_URL = "https://localhost:6061/chat";

// How often "typing" is sent while the user types, and how long it is shown after the last one.
const TYPING_SEND_EVERY_MS = 2500;
const TYPING_SHOW_FOR_MS = 4000;

const QUICK_REPLIES = ["chat.quick.dates", "chat.quick.evening", "chat.quick.pets"];

const isSameDay = (a, b) => new Date(a).toDateString() === new Date(b).toDateString();

const dayLabel = (date) => {
  const d = new Date(date);
  const today = new Date();
  const yesterday = new Date();
  yesterday.setDate(today.getDate() - 1);
  if (isSameDay(d, today)) return i18n.t("chat.today");
  if (isSameDay(d, yesterday)) return i18n.t("chat.yesterday");
  return d.toLocaleDateString(currentLocale(), { day: "numeric", month: "long", year: "numeric" });
};

const STATUS = {
  connecting: { color: "orange.400", text: "chat.status.connecting" },
  connected: { color: "green.400", text: "chat.status.connected" },
  reconnecting: { color: "orange.400", text: "chat.status.reconnecting" },
  error: { color: "red.400", text: "chat.status.error" },
};

function ApartmentInfo({ apartment, apartmentId }) {
  const { t } = useTranslation();
  if (!apartment) return null;

  const contacts = [
    { icon: FaEnvelope, value: apartment.email },
    { icon: FaPhone, value: apartment.phoneNumber },
    { icon: FaTelegramPlane, value: apartment.telegram },
    { icon: FaInstagram, value: apartment.instagram },
  ].filter((c) => c.value);

  const image = apartment.images?.find((i) => i);

  return (
    <Stack spacing={4}>
      {image && <Image src={image} alt={apartment.title} borderRadius="xl" h="160px" objectFit="cover" />}
      <Box>
        <Heading size="md">{apartment.title}</Heading>
        <HStack spacing={1.5} color="gray.500" fontSize="sm" mt={1}>
          <Icon as={FaMapMarkerAlt} />
          <Text>{localizeAddress(apartment.address)}</Text>
        </HStack>
      </Box>
      <Text>
        <Text as="span" fontWeight="bold" fontSize="xl" color="brand.700">
          ${apartment.price}
        </Text>{" "}
        <Text as="span" color="gray.500" fontSize="sm">
          {t("listing.perNight")}
        </Text>
      </Text>
      <Divider />
      <Box>
        <Text fontSize="xs" color="gray.500" textTransform="uppercase" letterSpacing="wider" mb={2}>
          {t("chat.host")}
        </Text>
        <HStack spacing={3} mb={3}>
          <Avatar size="sm" name={apartment.owner} />
          <Text fontWeight="semibold">{apartment.owner}</Text>
        </HStack>
        <Stack spacing={2}>
          {contacts.map((c) => (
            <HStack key={c.value} spacing={2} fontSize="sm" color="gray.600">
              <Icon as={c.icon} color="brand.400" />
              <Text wordBreak="break-all">{c.value}</Text>
            </HStack>
          ))}
        </Stack>
      </Box>
      <Button as={RouterLink} to={`/apartments/${apartmentId}`} variant="outline">
        {t("chat.openApartment")}
      </Button>
    </Stack>
  );
}

function Chat() {
  const { t } = useTranslation();
  const { id: apartmentId, chatId: paramChatId } = useParams();
  const currentUserId = getCurrentUserId();

  const [apartment, setApartment] = useState(null);
  const [chatId, setChatId] = useState(paramChatId || null);
  const [chat, setChat] = useState(null);
  const [messages, setMessages] = useState([]);
  const [partner, setPartner] = useState(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState("");
  const [connection, setConnection] = useState(null);
  const [status, setStatus] = useState("connecting");
  const [sending, setSending] = useState(false);
  const [typingName, setTypingName] = useState("");

  const typingTimerRef = useRef(null);
  const lastTypingSentRef = useRef(0);

  const scrollRef = useRef(null);
  const formRef = useRef(null);
  const infoDrawer = useDisclosure();

  // Apartment info (side panel).
  useEffect(() => {
    if (!apartmentId) return;
    fetchApartment(apartmentId).then((data) => setApartment(data || null));
  }, [apartmentId]);

  // Chat and its history.
  useEffect(() => {
    let cancelled = false;

    const loadChat = async () => {
      setLoading(true);
      setLoadError("");
      try {
        let idToUse = chatId;
        if (!idToUse && apartmentId) {
          const chatData = await fetchChatByApartmentId(apartmentId);
          idToUse = chatData?.id || chatData?.Id;
          if (!idToUse) throw new Error(i18n.t("chat.notExists"));
          if (!cancelled) setChatId(idToUse);
        }
        const chatDetail = await fetchChatById(idToUse);
        if (!cancelled) {
          setChat(chatDetail);
          setMessages(chatDetail.messages || []);
        }
      } catch (err) {
        if (!cancelled) setLoadError(err.message || i18n.t("chat.loadFailed"));
      } finally {
        if (!cancelled) setLoading(false);
      }
    };

    loadChat();
    return () => {
      cancelled = true;
    };
  }, [chatId, apartmentId]);

  // The other participant (header avatar and name).
  useEffect(() => {
    const partnerId = chat?.usersId?.find((id) => id !== currentUserId);
    if (!partnerId) return;
    getUserById(partnerId).then((u) => setPartner(u || null));
  }, [chat, currentUserId]);

  // Real-time connection.
  useEffect(() => {
    if (!chatId || loadError) return undefined;

    const conn = new HubConnectionBuilder()
      .withUrl(HUB_URL, { accessTokenFactory: () => getCurrentToken() })
      .withAutomaticReconnect()
      .build();

    conn.on("ReceiveMessage", (id, userId, username, messageText, createdAt, connectionId, attachments) => {
      addMessage({ id, userId, userName: username, message: messageText, createdAt, connectionId, attachments: attachments || [] });
      // The message has arrived, so its author is no longer typing.
      if (userId !== currentUserId) stopTyping();
    });
    // The other participant is typing: show it for a few seconds; every new event extends the time.
    conn.on("UserTyping", (_chatId, userId, username) => {
      if (userId === currentUserId) return; // the same user in another tab
      setTypingName(username || " ");
      clearTimeout(typingTimerRef.current);
      typingTimerRef.current = setTimeout(() => setTypingName(""), TYPING_SHOW_FOR_MS);
    });
    conn.onreconnecting(() => setStatus("reconnecting"));
    conn.onreconnected(async () => {
      // Groups are per connection: join again after a reconnect.
      try {
        await conn.invoke("JoinChat", { chatId });
        setStatus("connected");
      } catch {
        setStatus("error");
      }
    });
    conn.onclose(() => setStatus("error"));

    setStatus("connecting");
    (async () => {
      try {
        await conn.start();
        await conn.invoke("JoinChat", { chatId });
        setConnection(conn);
        setStatus("connected");
      } catch (error) {
        console.error(error);
        setStatus("error");
      }
    })();

    return () => {
      conn.stop();
      setConnection(null);
      stopTyping();
    };
    // addMessage and stopTyping only use state setters and refs, so they never go stale.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [chatId, loadError, currentUserId]);

  // Keep the newest message in view (scroll the message list, not the whole page).
  useEffect(() => {
    const el = scrollRef.current;
    if (el) el.scrollTo({ top: el.scrollHeight, behavior: "smooth" });
  }, [messages]);

  // Messages may come twice (from SignalR and from the upload answer): the id decides.
  function addMessage(message) {
    setMessages((prev) => (prev.some((m) => m.id === message.id) ? prev : [...prev, message]));
  }

  function stopTyping() {
    clearTimeout(typingTimerRef.current);
    setTypingName("");
  }

  // Tells the other participant that we are typing, at most once every few seconds.
  const onTyping = () => {
    const now = Date.now();
    if (!connection || now - lastTypingSentRef.current < TYPING_SEND_EVERY_MS) return;
    lastTypingSentRef.current = now;
    connection.invoke("Typing", chatId).catch(() => {});
  };

  // Text goes through SignalR; files are uploaded over HTTP and the server then delivers the message through SignalR.
  // Returns true, false (connection problem) or an error text to show under the input.
  const onSendMessage = async (text, files = []) => {
    if (!connection) return false;
    setSending(true);
    try {
      if (files.length > 0) {
        addMessage(await sendMessageWithFiles(chatId, text, files));
      } else {
        await connection.invoke("SendMessage", { chatId, message: text });
      }
      lastTypingSentRef.current = 0;
      return true;
    } catch (error) {
      if (files.length > 0) return error.message;
      setStatus(connection.state === "Connected" ? "connected" : "error");
      return false;
    } finally {
      setSending(false);
    }
  };

  const partnerName =
    partner ? `${partner.firstName ?? ""} ${partner.lastName ?? ""}`.trim() || partner.userName : apartment?.owner;

  const grouped = useMemo(
    () =>
      messages.map((msg, i) => {
        const prev = messages[i - 1];
        const newDay = !prev || !isSameDay(prev.createdAt, msg.createdAt);
        return { msg, newDay, isFirstInGroup: newDay || prev.userId !== msg.userId };
      }),
    [messages]
  );

  const statusInfo = STATUS[status];

  return (
    <Box maxW="7xl" mx="auto" px={{ base: 2, md: 8 }} py={{ base: 2, md: 6 }}>
      <Flex
        h={{ base: "calc(100vh - 80px)", md: "calc(100vh - 112px)" }}
        minH="480px"
        bg="white"
        borderRadius="card"
        boxShadow="card"
        overflow="hidden"
      >
        {/* Conversation */}
        <Flex direction="column" flex="1" minW={0}>
          {/* Header */}
          <Flex align="center" gap={3} px={{ base: 3, md: 5 }} py={3} borderBottomWidth="1px" borderColor="gray.100">
            <IconButton
              as={RouterLink}
              to={`/apartments/${apartmentId}`}
              icon={<FaArrowLeft />}
              aria-label={t("apartments.backToApartment")}
              variant="ghost"
              size="sm"
            />
            <Avatar size="sm" name={partnerName} src={partner?.image} />
            <Box flex="1" minW={0}>
              <Text fontWeight="bold" noOfLines={1}>
                {partnerName || t("chat.conversation")}
              </Text>
              <HStack spacing={1.5}>
                <Circle size="8px" bg={statusInfo.color} />
                {typingName ? (
                  <Text fontSize="xs" color="brand.500" fontWeight="semibold" noOfLines={1} aria-live="polite">
                    {typingName.trim() ? t("chat.typing", { name: typingName }) : t("chat.someoneTyping")}
                  </Text>
                ) : (
                  <Text fontSize="xs" color="gray.500" noOfLines={1}>
                    {t(statusInfo.text)}
                    {apartment ? ` · ${apartment.title}` : ""}
                  </Text>
                )}
              </HStack>
            </Box>
            <Tooltip label={t("chat.details")} hasArrow>
              <IconButton
                display={{ base: "inline-flex", lg: "none" }}
                icon={<FaInfoCircle />}
                aria-label={t("chat.details")}
                variant="ghost"
                onClick={infoDrawer.onOpen}
              />
            </Tooltip>
          </Flex>

          {/* Messages */}
          <Flex ref={scrollRef} direction="column" flex="1" overflowY="auto" px={{ base: 3, md: 6 }} py={4} bg="gray.50">
            {loading ? (
              <Stack spacing={3}>
                <Skeleton h="44px" w="55%" borderRadius="2xl" />
                <Skeleton h="44px" w="40%" borderRadius="2xl" alignSelf="flex-end" />
                <Skeleton h="64px" w="60%" borderRadius="2xl" />
              </Stack>
            ) : loadError ? (
              <Alert status="error" borderRadius="lg">
                <AlertIcon />
                <AlertDescription>{loadError}</AlertDescription>
              </Alert>
            ) : grouped.length === 0 ? (
              <Flex direction="column" align="center" justify="center" flex="1" textAlign="center" gap={3} py={8}>
                <Text fontWeight="semibold">{t("chat.noMessages")}</Text>
                <Text color="gray.500" fontSize="sm" maxW="sm">
                  {t("chat.quickStart")}
                </Text>
                <Wrap justify="center" spacing={2} mt={2}>
                  {QUICK_REPLIES.map((q) => (
                    <WrapItem key={q}>
                      <Button size="sm" variant="outline" borderRadius="full" onClick={() => formRef.current?.fill(t(q))}>
                        {t(q)}
                      </Button>
                    </WrapItem>
                  ))}
                </Wrap>
              </Flex>
            ) : (
              grouped.map(({ msg, newDay, isFirstInGroup }) => (
                <Fragment key={msg.id}>
                  {newDay && (
                    <Flex align="center" gap={3} my={4}>
                      <Divider />
                      <Text fontSize="xs" color="gray.500" whiteSpace="nowrap" fontWeight="semibold">
                        {dayLabel(msg.createdAt)}
                      </Text>
                      <Divider />
                    </Flex>
                  )}
                  <Message message={msg} chatId={chatId} isOwn={msg.userId === currentUserId} isFirstInGroup={isFirstInGroup} />
                </Fragment>
              ))
            )}
          </Flex>

          {/* Input */}
          <Box px={{ base: 3, md: 5 }} py={3} borderTopWidth="1px" borderColor="gray.100">
            {status === "error" && !loadError && (
              <Text fontSize="xs" color="red.500" mb={2}>
                {t("chat.connectionLost")}
              </Text>
            )}
            <CreateMessageForm
              ref={formRef}
              onSend={onSendMessage}
              onTyping={onTyping}
              isSending={sending}
              isDisabled={!connection || Boolean(loadError)}
              placeholder={status === "connected" ? t("chat.placeholder") : t(statusInfo.text)}
            />
          </Box>
        </Flex>

        {/* Apartment info (desktop) */}
        <Box
          display={{ base: "none", lg: "block" }}
          w="320px"
          flexShrink={0}
          borderLeftWidth="1px"
          borderColor="gray.100"
          p={5}
          overflowY="auto"
        >
          {apartment ? <ApartmentInfo apartment={apartment} apartmentId={apartmentId} /> : <Skeleton h="300px" borderRadius="xl" />}
        </Box>
      </Flex>

      {/* Apartment info (mobile) */}
      <Drawer isOpen={infoDrawer.isOpen} onClose={infoDrawer.onClose} placement="right">
        <DrawerOverlay />
        <DrawerContent>
          <DrawerCloseButton />
          <DrawerHeader>{t("chat.apartment")}</DrawerHeader>
          <DrawerBody>
            <ApartmentInfo apartment={apartment} apartmentId={apartmentId} />
          </DrawerBody>
        </DrawerContent>
      </Drawer>
    </Box>
  );
}

export default Chat;
