import { useCallback, useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import i18n, { currentLocale } from "../../i18n";
import {
  Alert,
  AlertIcon,
  Badge,
  Box,
  Button,
  Flex,
  Heading,
  HStack,
  Icon,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Table,
  TableContainer,
  Tbody,
  Td,
  Text,
  Th,
  Thead,
  Tr,
  useToast,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaBolt, FaCheckCircle, FaRobot, FaSync } from "react-icons/fa";
import {
  adminAnalyseDiscrepancy,
  adminApplyRepair,
  adminBreakData,
  adminDeleteDeadMessages,
  adminGetConsistency,
  adminRetryDeadMessages,
  adminRunAudit,
} from "../../services/admin";
import ConfirmDialog from "../../components/admin/ConfirmDialog";

// Kinds of discrepancies, repair actions and causes come from the API as enum names.
const title = (type) => i18n.t(`admin.consistency.titles.${type}`, { defaultValue: type });
const causeName = (cause) => i18n.t(`admin.consistency.causes.${cause}`, { defaultValue: cause });

// Actions a guest would notice.
const CONFIRM = new Set(["RejectReservation", "RefundPayment", "CloseOrder"]);

const actionLabel = (action, type) =>
  action === "AskPartnerToRepeat" && type === "ReservationWithoutOrder"
    ? i18n.t("admin.consistency.actions.RestoreOrder")
    : i18n.t(`admin.consistency.actions.${action}`, { defaultValue: action });

const date = (iso) => new Date(iso).toLocaleDateString(currentLocale(), { day: "numeric", month: "short", year: "numeric", timeZone: "UTC" });
const clock = (iso) => new Date(iso).toLocaleString(currentLocale(), { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit", second: "2-digit" });

const duration = (from, to) => {
  const seconds = Math.max(0, Math.round((new Date(to) - new Date(from)) / 1000));
  if (seconds < 90) return i18n.t("admin.consistency.seconds", { value: seconds });
  if (seconds < 5400) return i18n.t("admin.consistency.minutes", { value: Math.round(seconds / 60) });
  return i18n.t("admin.consistency.hours", { value: Math.round(seconds / 3600) });
};

function Card({ children, ...props }) {
  return (
    <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 4, md: 6 }} minW={0} {...props}>
      {children}
    </Box>
  );
}

function Side({ title, value }) {
  return (
    <Box bg="gray.50" borderRadius="lg" px={4} py={3}>
      <Text fontSize="xs" color="gray.500">
        {title}
      </Text>
      <Text fontWeight="semibold">{value}</Text>
    </Box>
  );
}

/** The model's opinion. It only suggests: the buttons below do the work. */
function Analysis({ item }) {
  const { t } = useTranslation();
  const { cause, confidence, explanation, consequences, recommendedAction, model } = item.analysis;
  return (
    <Box mt={4} borderWidth="1px" borderColor="brand.200" bg="brand.50" borderRadius="lg" p={4}>
      <HStack justify="space-between" align="start" mb={2} wrap="wrap">
        <HStack>
          <Icon as={FaRobot} color="brand.600" />
          <Text fontWeight="semibold">{causeName(cause)}</Text>
        </HStack>
        <Text fontSize="xs" color="gray.600">
          {t("admin.consistency.confidence", { value: t(`admin.consistency.level.${confidence}`, { defaultValue: confidence }), model })}
        </Text>
      </HStack>
      <Text fontSize="sm">{explanation}</Text>
      <Text fontSize="sm" mt={3}>
        <b>{t("admin.consistency.suggestion", { action: actionLabel(recommendedAction, item.type).toLowerCase() })}</b> {consequences}
      </Text>
    </Box>
  );
}

function OpenDiscrepancy({ item, busy, onAction, onAnalyse, aiAvailable }) {
  const { t } = useTranslation();
  const state = item.status === "Suspected" ? ["gray", t("admin.consistency.state.checking")] : item.status === "Ignored" ? ["gray", t("admin.consistency.state.ignored")] : item.needsAdmin ? ["red", t("admin.consistency.state.needsAdmin")] : ["orange", t("admin.consistency.state.repairing")];

  return (
    <Card>
      <Flex justify="space-between" align="start" gap={3} wrap="wrap">
        <Box minW={0}>
          <Heading size="sm">{title(item.type)}</Heading>
          <Text color="gray.600" mt={1}>
            {item.description}
          </Text>
          <Text color="gray.500" fontSize="sm" mt={1}>
            {t("admin.consistency.where", { hotel: item.hotelName ?? t("admin.consistency.deletedHotel"), room: item.roomNumber, from: date(item.checkIn), to: date(item.checkOut), found: clock(item.firstSeenAt) })}
          </Text>
        </Box>
        <Badge colorScheme={state[0]} borderRadius="full" px={3} py={1}>
          {state[1]}
        </Badge>
      </Flex>

      <SimpleGrid columns={{ base: 1, md: 2 }} spacing={3} mt={4}>
        <Side title="BookTheRoom" value={item.siteState} />
        <Side title={item.partner ?? "Braintree"} value={item.otherState} />
      </SimpleGrid>

      {item.lastAction && (
        <Text fontSize="sm" color="gray.500" mt={3}>
          {item.lastActionBy ? `${item.lastActionBy}: ` : `${t("admin.consistency.automatically")}: `}
          {actionLabel(item.lastAction, item.type).toLowerCase()}, {clock(item.lastActionAt)}
          {item.autoAttempts > 1 && ` (${t("admin.consistency.attempts", { count: item.autoAttempts })})`}
          {item.status === "Open" && `. ${t("admin.consistency.nextCheck")}`}
        </Text>
      )}

      {item.analysis && <Analysis item={item} />}

      {item.actions.length > 0 && (
        <Wrap mt={4} spacing={2}>
          {item.actions.map((action, index) => (
            <WrapItem key={action}>
              <Button
                size="sm"
                variant={(item.analysis ? action === item.analysis.recommendedAction : index === 0) ? "solid" : action === "Ignore" ? "ghost" : "outline"}
                isLoading={busy === `${item.id}:${action}`}
                isDisabled={Boolean(busy)}
                onClick={() => onAction(item, action)}
              >
                {actionLabel(action, item.type)}
              </Button>
            </WrapItem>
          ))}
          {aiAvailable && (
            <WrapItem>
              <Button size="sm" variant="ghost" leftIcon={<FaRobot />} isLoading={busy === `ai:${item.id}`} loadingText={t("admin.consistency.thinking")} isDisabled={Boolean(busy)} onClick={() => onAnalyse(item)}>
                {item.analysis ? t("admin.consistency.askAgain") : t("admin.consistency.explain")}
              </Button>
            </WrapItem>
          )}
        </Wrap>
      )}
    </Card>
  );
}

/** /admin/consistency: differences between the site, the partners and the payments. */
function AdminConsistency() {
  const { t } = useTranslation();
  const toast = useToast();
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState("");
  const [confirm, setConfirm] = useState(null); // { title, text, label, run }
  const [faultOrder, setFaultOrder] = useState("");
  const mounted = useRef(true);

  const load = useCallback(async () => {
    const result = await adminGetConsistency();
    if (!mounted.current) return;
    if (result.ok) {
      setData(result.data);
      setError("");
    } else {
      setError(result.message);
    }
  }, []);

  useEffect(() => {
    mounted.current = true;
    load();
    const timer = setInterval(() => !document.hidden && load(), 5000);
    return () => {
      mounted.current = false;
      clearInterval(timer);
    };
  }, [load]);

  const run = async (key, request, success) => {
    setBusy(key);
    const result = await request();
    if (!mounted.current) return;
    setBusy("");
    setConfirm(null);
    toast({ title: result.ok ? success : result.message, status: result.ok ? "success" : "error", duration: 4000, isClosable: true });
    load();
  };

  const onAction = (item, action) => {
    const start = () => run(`${item.id}:${action}`, () => adminApplyRepair(item.id, action), t("admin.consistency.done"));
    if (!CONFIRM.has(action)) return start();
    return setConfirm({ title: `${actionLabel(action, item.type)}?`, text: t(`admin.consistency.confirm.${action}`), label: actionLabel(action, item.type), run: start });
  };

  if (!data) {
    return error ? (
      <Alert status="error" borderRadius="md">
        <AlertIcon />
        {error}
      </Alert>
    ) : (
      <Stack spacing={5}>
        <Skeleton h="60px" borderRadius="card" />
        <Skeleton h="140px" borderRadius="card" />
        <Skeleton h="240px" borderRadius="card" />
      </Stack>
    );
  }

  const { overview, queues, faultsEnabled } = data;
  const unresolved = overview.discrepancies.filter((d) => d.status !== "Resolved");
  // What needs a person goes first.
  const order = (d) => (d.needsAdmin ? 0 : d.status === "Open" ? 1 : d.status === "Suspected" ? 2 : 3);
  const active = [...unresolved].sort((a, b) => order(a) - order(b));
  const history = overview.discrepancies.filter((d) => d.status === "Resolved");
  const selectedOrder = overview.partnerOrders.some((o) => String(o.id) === faultOrder) ? faultOrder : String(overview.partnerOrders[0]?.id ?? "");

  const breakData = (fault, success) => run(`fault:${fault}`, () => adminBreakData(fault, selectedOrder || 0), success);

  return (
    <Stack spacing={8}>
      <Flex justify="space-between" align={{ base: "flex-start", sm: "center" }} direction={{ base: "column", sm: "row" }} gap={3}>
        <Box>
          <Heading size="lg">{t("admin.nav.consistency")}</Heading>
          <Text color="gray.500">{t("admin.consistency.subtitle")}</Text>
        </Box>
        <Button leftIcon={<FaSync />} isLoading={busy === "audit"} isDisabled={Boolean(busy)} onClick={() => run("audit", adminRunAudit, t("admin.consistency.checkStarted"))}>
          {t("admin.consistency.checkNow")}
        </Button>
      </Flex>

      {error && (
        <Alert status="warning" borderRadius="md">
          <AlertIcon />
          {error} {t("admin.consistency.outdated")}
        </Alert>
      )}

      <SimpleGrid columns={{ base: 1, sm: 2, xl: 4 }} spacing={5}>
        {overview.partners.map((partner) => (
          <Card key={partner.name}>
            <HStack justify="space-between" mb={2}>
              <Text fontWeight="semibold">{partner.name}</Text>
              <Badge colorScheme={partner.isSilent ? "red" : "green"} borderRadius="full" px={2}>
                {partner.isSilent ? t("admin.consistency.notResponding") : t("admin.consistency.connected")}
              </Badge>
            </HStack>
            <Text fontSize="sm" color="gray.500">
              {partner.reportedAt ? t("admin.consistency.lastReport", { time: clock(partner.reportedAt) }) : t("admin.consistency.neverReported")}
            </Text>
            <Text fontSize="sm" color="gray.500">
              {t("admin.consistency.partnerCounts", { reservations: partner.reservations, blocks: partner.blocks })}
            </Text>
          </Card>
        ))}
        <Card>
          <HStack justify="space-between" mb={2}>
            <Text fontWeight="semibold">{t("admin.consistency.outbox")}</Text>
            <Badge colorScheme={overview.outboxPending > 0 && queues === null ? "red" : "green"} borderRadius="full" px={2}>
              {overview.outboxPending === 0 ? t("admin.consistency.allSent") : t("admin.consistency.waiting", { count: overview.outboxPending })}
            </Badge>
          </HStack>
          <Text fontSize="sm" color="gray.500">
            {overview.outboxOldestAt ? t("admin.consistency.oldest", { time: clock(overview.outboxOldestAt) }) : t("admin.consistency.nothingWaiting")}
          </Text>
        </Card>
        <Card>
          <HStack justify="space-between" mb={2}>
            <Text fontWeight="semibold">{t("assistant.title")}</Text>
            <Badge colorScheme={!overview.ai.isAvailable ? "gray" : overview.ai.spentTodayUsd >= overview.ai.dailyBudgetUsd ? "red" : "green"} borderRadius="full" px={2}>
              {!overview.ai.isAvailable ? t("admin.consistency.off") : overview.ai.spentTodayUsd >= overview.ai.dailyBudgetUsd ? t("admin.consistency.limit") : t("admin.consistency.on")}
            </Badge>
          </HStack>
          <Text fontSize="sm" color="gray.500">
            {overview.ai.isAvailable ? t("admin.consistency.spent", { spent: overview.ai.spentTodayUsd.toFixed(3), budget: overview.ai.dailyBudgetUsd.toFixed(2) }) : t("admin.consistency.noKey")}
          </Text>
        </Card>
      </SimpleGrid>

      <Stack spacing={4}>
        <Heading size="md">{t("admin.consistency.discrepancies")}</Heading>
        {active.length === 0 ? (
          <Card>
            <HStack spacing={3}>
              <Icon as={FaCheckCircle} color="green.500" boxSize={6} />
              <Text>{t("admin.consistency.allAgree")}</Text>
            </HStack>
          </Card>
        ) : (
          active.map((item) => (
            <OpenDiscrepancy
              key={item.id}
              item={item}
              busy={busy}
              onAction={onAction}
              aiAvailable={overview.ai.isAvailable}
              onAnalyse={(d) => run(`ai:${d.id}`, () => adminAnalyseDiscrepancy(d.id), t("admin.consistency.analysisReady"))}
            />
          ))
        )}
      </Stack>

      <Card>
        <Heading size="md" mb={4}>
          {t("admin.consistency.queues")}
        </Heading>
        {queues === null ? (
          <Alert status="error" borderRadius="md">
            <AlertIcon />
            {t("admin.consistency.noRabbit")}
          </Alert>
        ) : (
          <TableContainer>
            <Table size="sm">
              <Thead>
                <Tr>
                  <Th>{t("admin.consistency.queue.name")}</Th>
                  <Th isNumeric>{t("admin.consistency.queue.waiting")}</Th>
                  <Th isNumeric>{t("admin.consistency.queue.retrying")}</Th>
                  <Th isNumeric>{t("admin.consistency.queue.failed")}</Th>
                  <Th>{t("admin.consistency.queue.receiver")}</Th>
                </Tr>
              </Thead>
              <Tbody>
                {queues.map((queue) => (
                  <Tr key={queue.name}>
                    <Td>{queue.name}</Td>
                    <Td isNumeric>{queue.messages}</Td>
                    <Td isNumeric>{queue.retrying}</Td>
                    <Td isNumeric fontWeight={queue.dead ? "bold" : "normal"} color={queue.dead ? "red.600" : undefined}>
                      {queue.dead}
                    </Td>
                    <Td>{queue.consumers > 0 ? t("admin.consistency.connected") : t("admin.consistency.disconnected")}</Td>
                  </Tr>
                ))}
              </Tbody>
            </Table>
          </TableContainer>
        )}
        {(queues ?? [])
          .filter((queue) => queue.dead > 0)
          .map((queue) => (
            <Box key={queue.name} mt={5} borderWidth="1px" borderColor="red.200" borderRadius="lg" p={4}>
              <Text fontWeight="semibold">
                {queue.name}: {t("admin.consistency.deadCount", { count: queue.dead })}
              </Text>
              <Stack spacing={1} mt={2}>
                {queue.deadMessages.map((message, index) => (
                  <Text key={message.messageId ?? index} fontSize="sm" color="gray.600" wordBreak="break-word">
                    <b>{message.type ?? t("admin.consistency.unknownType")}</b>: {message.error ?? t("admin.consistency.noErrorText")}
                  </Text>
                ))}
              </Stack>
              <Wrap mt={3}>
                <WrapItem>
                  <Button size="sm" isDisabled={Boolean(busy)} onClick={() => run(`retry:${queue.name}`, () => adminRetryDeadMessages(queue.name), t("admin.consistency.retried"))}>
                    {t("admin.consistency.processAgain")}
                  </Button>
                </WrapItem>
                <WrapItem>
                  <Button
                    size="sm"
                    variant="outline"
                    isDisabled={Boolean(busy)}
                    onClick={() =>
                      setConfirm({
                        title: t("admin.consistency.deleteDeadTitle"),
                        text: t("admin.consistency.deleteDeadText"),
                        label: t("common.delete"),
                        run: () => run(`delete:${queue.name}`, () => adminDeleteDeadMessages(queue.name), t("admin.consistency.deadDeleted")),
                      })
                    }
                  >
                    {t("common.delete")}
                  </Button>
                </WrapItem>
              </Wrap>
            </Box>
          ))}
      </Card>

      <Card>
        <Heading size="md" mb={4}>
          {t("admin.consistency.resolved")}
        </Heading>
        {history.length === 0 ? (
          <Text color="gray.500">{t("admin.consistency.noneResolved")}</Text>
        ) : (
          <TableContainer>
            <Table size="sm">
              <Thead>
                <Tr>
                  <Th>{t("admin.consistency.history.problem")}</Th>
                  <Th>{t("admin.consistency.history.with")}</Th>
                  <Th>{t("admin.rooms.columns.room")}</Th>
                  <Th>{t("admin.consistency.history.found")}</Th>
                  <Th>{t("admin.consistency.history.lasted")}</Th>
                  <Th>{t("admin.consistency.history.how")}</Th>
                </Tr>
              </Thead>
              <Tbody>
                {history.map((d) => (
                  <Tr key={d.id}>
                    <Td whiteSpace="normal" minW="170px">{title(d.type)}</Td>
                    <Td>{d.partner ?? "Braintree"}</Td>
                    <Td whiteSpace="normal" minW="150px">
                      {d.hotelName ? `${d.hotelName}, ` : ""}
                      {d.roomNumber}
                    </Td>
                    <Td>{clock(d.firstSeenAt)}</Td>
                    <Td>{duration(d.firstSeenAt, d.resolvedAt)}</Td>
                    <Td whiteSpace="normal" minW="150px">{!d.lastAction ? t("admin.consistency.byItself") : d.lastActionBy ? `${d.lastActionBy}: ${actionLabel(d.lastAction, d.type).toLowerCase()}` : t("admin.consistency.automatically")}</Td>
                  </Tr>
                ))}
              </Tbody>
            </Table>
          </TableContainer>
        )}
      </Card>

      {faultsEnabled && (
        <Card borderWidth="1px" borderStyle="dashed" borderColor="accent.400" boxShadow="none">
          <HStack mb={1}>
            <Icon as={FaBolt} color="accent.500" />
            <Heading size="md">{t("admin.consistency.faults.title")}</Heading>
          </HStack>
          <Text color="gray.500" mb={4}>
            {t("admin.consistency.faults.text")}
          </Text>

          {overview.partnerOrders.length > 0 ? (
            <Flex gap={3} wrap="wrap" align="center" mb={4}>
              <Select maxW="420px" size="sm" value={selectedOrder} onChange={(e) => setFaultOrder(e.target.value)} aria-label={t("admin.consistency.faults.order")}>
                {overview.partnerOrders.map((o) => (
                  <option key={o.id} value={o.id}>
                    {t("admin.consistency.faults.orderOption", { id: o.id, partner: o.partner, hotel: o.hotelName, room: o.roomNumber, date: date(o.checkIn) })}
                  </option>
                ))}
              </Select>
              <Button size="sm" variant="outline" isDisabled={Boolean(busy)} onClick={() => breakData("lose-order", t("admin.consistency.faults.loseDone"))}>
                {t("admin.consistency.faults.lose")}
              </Button>
              <Button size="sm" variant="outline" isDisabled={Boolean(busy)} onClick={() => breakData("close-silently", t("admin.consistency.faults.closeDone"))}>
                {t("admin.consistency.faults.close")}
              </Button>
            </Flex>
          ) : (
            <Text fontSize="sm" color="gray.600" mb={4}>
              {t("admin.consistency.faults.noOrders")}
            </Text>
          )}

          <Wrap spacing={3}>
            <WrapItem>
              <Button size="sm" variant="outline" isDisabled={Boolean(busy)} onClick={() => breakData("book-silently", t("admin.consistency.faults.bookDone"))}>
                {t("admin.consistency.faults.book")}
              </Button>
            </WrapItem>
            <WrapItem>
              <Button size="sm" variant="outline" isDisabled={Boolean(busy)} onClick={() => breakData("broken-message", t("admin.consistency.faults.brokenDone"))}>
                {t("admin.consistency.faults.broken")}
              </Button>
            </WrapItem>
            <WrapItem>
              <Button size="sm" variant="ghost" isDisabled={Boolean(busy)} onClick={() => breakData("cleanup", t("admin.consistency.faults.cleanupDone"))}>
                {t("admin.consistency.faults.cleanup")}
              </Button>
            </WrapItem>
          </Wrap>
        </Card>
      )}

      <ConfirmDialog
        isOpen={Boolean(confirm)}
        onClose={() => setConfirm(null)}
        onConfirm={() => confirm?.run()}
        isLoading={Boolean(busy)}
        title={confirm?.title}
        confirmLabel={confirm?.label}
      >
        {confirm?.text}
      </ConfirmDialog>
    </Stack>
  );
}

export default AdminConsistency;
