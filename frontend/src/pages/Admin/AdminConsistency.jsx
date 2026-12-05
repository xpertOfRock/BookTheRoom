import { useCallback, useEffect, useRef, useState } from "react";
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

const TITLES = {
  ReservationWithoutOrder: "Sold by a partner, no order on the site",
  ReservationOutdated: "Booking states differ",
  RequestNotAnswered: "Request without an answer",
  StaleBlock: "Free room is not sold",
  MissingBlock: "Occupied room can be sold",
  PaidButClosed: "Charged, but the order is closed",
  ConfirmedButUnpaid: "Confirmed, but not paid",
};

const ACTIONS = {
  ResendOrderState: "Send the current state again",
  AskPartnerToRepeat: "Ask the partner to repeat the request",
  RejectReservation: "Cancel it at the partner",
  RefundPayment: "Refund the payment",
  CloseOrder: "Close the order",
  Ignore: "Leave as it is",
};

const CAUSES = {
  EventNotSent: "The event has not been sent yet",
  ProcessingFailed: "The receiver could not process the message",
  PartnerUnavailable: "The partner is not responding",
  ChangedWithoutEvent: "The data was changed past the application",
  OrderDeleted: "The order was deleted from the site",
  RequestLost: "The partner’s request was lost",
  PaymentMismatch: "The order and the payment contradict each other",
  Unknown: "The cause can’t be told from the stored events",
};

// Actions a guest would notice.
const CONFIRM = {
  RejectReservation: "The guest of the partner will lose this reservation.",
  RefundPayment: "The money will be returned to the guest’s card. This can’t be undone.",
  CloseOrder: "The guest will lose the booking and the room will be free for others.",
};

const actionLabel = (action, type) =>
  action === "AskPartnerToRepeat" && type === "ReservationWithoutOrder" ? "Restore the order" : ACTIONS[action] ?? action;

const date = (iso) => new Date(iso).toLocaleDateString("en-GB", { day: "numeric", month: "short", year: "numeric", timeZone: "UTC" });
const clock = (iso) => new Date(iso).toLocaleString("en-GB", { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit", second: "2-digit" });

const duration = (from, to) => {
  const seconds = Math.max(0, Math.round((new Date(to) - new Date(from)) / 1000));
  if (seconds < 90) return `${seconds} s`;
  if (seconds < 5400) return `${Math.round(seconds / 60)} min`;
  return `${Math.round(seconds / 3600)} h`;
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
  const { cause, confidence, explanation, consequences, recommendedAction, model } = item.analysis;
  return (
    <Box mt={4} borderWidth="1px" borderColor="brand.200" bg="brand.50" borderRadius="lg" p={4}>
      <HStack justify="space-between" align="start" mb={2} wrap="wrap">
        <HStack>
          <Icon as={FaRobot} color="brand.600" />
          <Text fontWeight="semibold">{CAUSES[cause] ?? cause}</Text>
        </HStack>
        <Text fontSize="xs" color="gray.600">
          {confidence} confidence, {model}
        </Text>
      </HStack>
      <Text fontSize="sm">{explanation}</Text>
      <Text fontSize="sm" mt={3}>
        <b>Suggestion: {actionLabel(recommendedAction, item.type).toLowerCase()}.</b> {consequences}
      </Text>
    </Box>
  );
}

function OpenDiscrepancy({ item, busy, onAction, onAnalyse, aiAvailable }) {
  const state = item.status === "Suspected" ? ["gray", "Checking"] : item.status === "Ignored" ? ["gray", "Left as it is"] : item.needsAdmin ? ["red", "Needs a decision"] : ["orange", "Being repaired"];

  return (
    <Card>
      <Flex justify="space-between" align="start" gap={3} wrap="wrap">
        <Box minW={0}>
          <Heading size="sm">{TITLES[item.type] ?? item.type}</Heading>
          <Text color="gray.600" mt={1}>
            {item.description}
          </Text>
          <Text color="gray.500" fontSize="sm" mt={1}>
            {item.hotelName ?? "Deleted hotel"}, room {item.roomNumber}, {date(item.checkIn)} to {date(item.checkOut)}. Found {clock(item.firstSeenAt)}.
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
          {item.lastActionBy ? `${item.lastActionBy}: ` : "Automatically: "}
          {actionLabel(item.lastAction, item.type).toLowerCase()}, {clock(item.lastActionAt)}
          {item.autoAttempts > 1 && ` (${item.autoAttempts} attempts)`}
          {item.status === "Open" && ". The next check will show whether it helped."}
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
              <Button size="sm" variant="ghost" leftIcon={<FaRobot />} isLoading={busy === `ai:${item.id}`} loadingText="Thinking…" isDisabled={Boolean(busy)} onClick={() => onAnalyse(item)}>
                {item.analysis ? "Ask AI again" : "Explain with AI"}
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
    const start = () => run(`${item.id}:${action}`, () => adminApplyRepair(item.id, action), "Done. The next check will show the result.");
    if (!CONFIRM[action]) return start();
    return setConfirm({ title: `${actionLabel(action, item.type)}?`, text: CONFIRM[action], label: actionLabel(action, item.type), run: start });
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
          <Heading size="lg">Consistency</Heading>
          <Text color="gray.500">The site is compared with the partners every minute and with the payments every ten.</Text>
        </Box>
        <Button leftIcon={<FaSync />} isLoading={busy === "audit"} isDisabled={Boolean(busy)} onClick={() => run("audit", adminRunAudit, "The check has started.")}>
          Check now
        </Button>
      </Flex>

      {error && (
        <Alert status="warning" borderRadius="md">
          <AlertIcon />
          {error} The data below may be out of date.
        </Alert>
      )}

      <SimpleGrid columns={{ base: 1, sm: 2, xl: 4 }} spacing={5}>
        {overview.partners.map((partner) => (
          <Card key={partner.name}>
            <HStack justify="space-between" mb={2}>
              <Text fontWeight="semibold">{partner.name}</Text>
              <Badge colorScheme={partner.isSilent ? "red" : "green"} borderRadius="full" px={2}>
                {partner.isSilent ? "Not responding" : "Connected"}
              </Badge>
            </HStack>
            <Text fontSize="sm" color="gray.500">
              {partner.reportedAt ? `Last report ${clock(partner.reportedAt)}` : "Has never reported"}
            </Text>
            <Text fontSize="sm" color="gray.500">
              Own reservations: {partner.reservations}. Occupied by others: {partner.blocks}
            </Text>
          </Card>
        ))}
        <Card>
          <HStack justify="space-between" mb={2}>
            <Text fontWeight="semibold">Outgoing events</Text>
            <Badge colorScheme={overview.outboxPending > 0 && queues === null ? "red" : "green"} borderRadius="full" px={2}>
              {overview.outboxPending === 0 ? "All sent" : `${overview.outboxPending} waiting`}
            </Badge>
          </HStack>
          <Text fontSize="sm" color="gray.500">
            {overview.outboxOldestAt ? `The oldest has been waiting since ${clock(overview.outboxOldestAt)}` : "Nothing is waiting to be sent"}
          </Text>
        </Card>
        <Card>
          <HStack justify="space-between" mb={2}>
            <Text fontWeight="semibold">AI assistant</Text>
            <Badge colorScheme={!overview.ai.isAvailable ? "gray" : overview.ai.spentTodayUsd >= overview.ai.dailyBudgetUsd ? "red" : "green"} borderRadius="full" px={2}>
              {!overview.ai.isAvailable ? "Off" : overview.ai.spentTodayUsd >= overview.ai.dailyBudgetUsd ? "Limit reached" : "On"}
            </Badge>
          </HStack>
          <Text fontSize="sm" color="gray.500">
            {overview.ai.isAvailable ? `Spent today: $${overview.ai.spentTodayUsd.toFixed(3)} of $${overview.ai.dailyBudgetUsd.toFixed(2)}` : "No API key on the server"}
          </Text>
        </Card>
      </SimpleGrid>

      <Stack spacing={4}>
        <Heading size="md">Discrepancies</Heading>
        {active.length === 0 ? (
          <Card>
            <HStack spacing={3}>
              <Icon as={FaCheckCircle} color="green.500" boxSize={6} />
              <Text>The site, the partners and the payments agree.</Text>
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
              onAnalyse={(d) => run(`ai:${d.id}`, () => adminAnalyseDiscrepancy(d.id), "The analysis is ready.")}
            />
          ))
        )}
      </Stack>

      <Card>
        <Heading size="md" mb={4}>
          Message queues
        </Heading>
        {queues === null ? (
          <Alert status="error" borderRadius="md">
            <AlertIcon />
            RabbitMQ is not available. Bookings still work: their events are waiting in the database.
          </Alert>
        ) : (
          <TableContainer>
            <Table size="sm">
              <Thead>
                <Tr>
                  <Th>Queue</Th>
                  <Th isNumeric>Waiting</Th>
                  <Th isNumeric>Retrying</Th>
                  <Th isNumeric>Failed</Th>
                  <Th>Receiver</Th>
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
                    <Td>{queue.consumers > 0 ? "Connected" : "Disconnected"}</Td>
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
                {queue.name}: {queue.dead} message{queue.dead === 1 ? "" : "s"} could not be processed
              </Text>
              <Stack spacing={1} mt={2}>
                {queue.deadMessages.map((message, index) => (
                  <Text key={message.messageId ?? index} fontSize="sm" color="gray.600" wordBreak="break-word">
                    <b>{message.type ?? "Unknown type"}</b>: {message.error ?? "no error text"}
                  </Text>
                ))}
              </Stack>
              <Wrap mt={3}>
                <WrapItem>
                  <Button size="sm" isDisabled={Boolean(busy)} onClick={() => run(`retry:${queue.name}`, () => adminRetryDeadMessages(queue.name), "The messages were sent for processing again.")}>
                    Process again
                  </Button>
                </WrapItem>
                <WrapItem>
                  <Button
                    size="sm"
                    variant="outline"
                    isDisabled={Boolean(busy)}
                    onClick={() =>
                      setConfirm({
                        title: "Delete the failed messages?",
                        text: "They will never be processed. If they mattered, the next check will report the difference.",
                        label: "Delete",
                        run: () => run(`delete:${queue.name}`, () => adminDeleteDeadMessages(queue.name), "The messages were deleted."),
                      })
                    }
                  >
                    Delete
                  </Button>
                </WrapItem>
              </Wrap>
            </Box>
          ))}
      </Card>

      <Card>
        <Heading size="md" mb={4}>
          Resolved
        </Heading>
        {history.length === 0 ? (
          <Text color="gray.500">Nothing has been resolved yet.</Text>
        ) : (
          <TableContainer>
            <Table size="sm">
              <Thead>
                <Tr>
                  <Th>Problem</Th>
                  <Th>With</Th>
                  <Th>Room</Th>
                  <Th>Found</Th>
                  <Th>Lasted</Th>
                  <Th>How</Th>
                </Tr>
              </Thead>
              <Tbody>
                {history.map((d) => (
                  <Tr key={d.id}>
                    <Td whiteSpace="normal" minW="170px">{TITLES[d.type] ?? d.type}</Td>
                    <Td>{d.partner ?? "Braintree"}</Td>
                    <Td whiteSpace="normal" minW="150px">
                      {d.hotelName ? `${d.hotelName}, ` : ""}
                      {d.roomNumber}
                    </Td>
                    <Td>{clock(d.firstSeenAt)}</Td>
                    <Td>{duration(d.firstSeenAt, d.resolvedAt)}</Td>
                    <Td whiteSpace="normal" minW="150px">{!d.lastAction ? "By itself" : d.lastActionBy ? `${d.lastActionBy}: ${actionLabel(d.lastAction, d.type).toLowerCase()}` : "Automatically"}</Td>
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
            <Heading size="md">Break something</Heading>
          </HStack>
          <Text color="gray.500" mb={4}>
            For demonstrations, only in development mode. The data is changed without telling anyone, and the monitor has to find it.
          </Text>

          {overview.partnerOrders.length > 0 ? (
            <Flex gap={3} wrap="wrap" align="center" mb={4}>
              <Select maxW="420px" size="sm" value={selectedOrder} onChange={(e) => setFaultOrder(e.target.value)} aria-label="Booking of a partner">
                {overview.partnerOrders.map((o) => (
                  <option key={o.id} value={o.id}>
                    Order {o.id}, {o.partner}: {o.hotelName}, room {o.roomNumber}, {date(o.checkIn)}
                  </option>
                ))}
              </Select>
              <Button size="sm" variant="outline" isDisabled={Boolean(busy)} onClick={() => breakData("lose-order", "The order was deleted from the site.")}>
                Lose this order
              </Button>
              <Button size="sm" variant="outline" isDisabled={Boolean(busy)} onClick={() => breakData("close-silently", "The order was closed, the partners don’t know it.")}>
                Close it silently
              </Button>
            </Flex>
          ) : (
            <Text fontSize="sm" color="gray.600" mb={4}>
              Sell a room through a partner to be able to break its order.
            </Text>
          )}

          <Wrap spacing={3}>
            <WrapItem>
              <Button size="sm" variant="outline" isDisabled={Boolean(busy)} onClick={() => breakData("book-silently", "A room was booked, the partners don’t know it.")}>
                Book a room silently
              </Button>
            </WrapItem>
            <WrapItem>
              <Button size="sm" variant="outline" isDisabled={Boolean(busy)} onClick={() => breakData("broken-message", "Sent. It will be marked as failed after all retries, in about two minutes.")}>
                Send a broken message
              </Button>
            </WrapItem>
            <WrapItem>
              <Button size="sm" variant="ghost" isDisabled={Boolean(busy)} onClick={() => breakData("cleanup", "The demo bookings were cancelled.")}>
                Cancel demo bookings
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
