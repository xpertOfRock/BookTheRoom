import {
  Badge,
  Box,
  Flex,
  HStack,
  Icon,
  Skeleton,
  Stack,
  Tag,
  TagLabel,
  TagLeftIcon,
  Text,
  Tooltip,
  useBreakpointValue,
} from "@chakra-ui/react";
import { FaBed, FaCalendarAlt, FaHotel, FaMapMarkerAlt } from "react-icons/fa";
import EmptyState from "../ui/EmptyState";
import { ProfilePager, ProfileToolbar } from "./ProfileListControls";
import { getOrderStatus } from "../../constants/orderStatuses";
import { serviceInfo } from "../../constants/hotelServices";
import { useTranslation } from "react-i18next";
import { localizeAddress } from "../../i18n/names";

const SORT_OPTIONS = [
  { value: "date", label: "profile.orders.sort.date" },
  { value: "price", label: "apartments.sort.price" },
  { value: "status", label: "profile.orders.sort.status" },
];

const nightsBetween = (checkIn, checkOut) =>
  Math.max(1, Math.round((new Date(checkOut) - new Date(checkIn)) / 86400000));

// Everything the booking includes: the paid extras first, then the facilities included in the room price.
// Only the first few are shown as tags; the rest are folded into "+n" with a tooltip that lists them.
function OrderOptions({ extras = [], included = [] }) {
  const { t } = useTranslation();
  const maxVisible = useBreakpointValue({ base: 2, md: 4 }) ?? 4;

  const options = [
    ...extras.map(({ type, price }) => ({ type, paid: true, note: t("checkout.forStay", { amount: Number(price).toFixed(2) }) })),
    ...included.map((type) => ({ type, paid: false, note: t("checkout.includedInPrice") })),
  ];
  // Folding a single tag into "+1" would save no space.
  const visible = options.length > maxVisible ? options.slice(0, maxVisible - 1) : options;
  const hidden = options.slice(visible.length);

  const tag = ({ type, paid }) => {
    const { label, icon } = serviceInfo(type);
    return (
      <Tag size="sm" variant="subtle" colorScheme={paid ? "purple" : "green"}>
        <TagLeftIcon as={icon} />
        <TagLabel>{label}</TagLabel>
      </Tag>
    );
  };

  return (
    <>
      {visible.map((option) => (
        <Tooltip key={option.type} label={option.note} hasArrow>
          {tag(option)}
        </Tooltip>
      ))}
      {hidden.length > 0 && (
        <Tooltip
          hasArrow
          label={
            <Stack spacing={0.5} py={1} fontSize="xs">
              {hidden.filter((o) => o.paid).map(({ type, note }) => (
                <Text key={type}>
                  {serviceInfo(type).label} — {note}
                </Text>
              ))}
              {hidden.some((o) => !o.paid) && (
                <>
                  <Text fontWeight="bold" mt={hidden.some((o) => o.paid) ? 1.5 : 0}>
                    {t("checkout.includedInPrice")}
                  </Text>
                  {hidden.filter((o) => !o.paid).map(({ type }) => (
                    <Text key={type}>{serviceInfo(type).label}</Text>
                  ))}
                </>
              )}
            </Stack>
          }
        >
          <Tag size="sm" variant="outline" colorScheme="gray" cursor="default" tabIndex={0} aria-label={t("profile.orders.moreOptions", { count: hidden.length })}>
            +{hidden.length}
          </Tag>
        </Tooltip>
      )}
    </>
  );
}

function OrderCard({ order, formatDate }) {
  const { t } = useTranslation();
  const status = getOrderStatus(order.status);
  const nights = nightsBetween(order.checkIn, order.checkOut);

  return (
    <Box
      bg="white"
      borderWidth="1px"
      borderColor="gray.100"
      borderLeftWidth="4px"
      borderLeftColor={`${status.colorScheme}.400`}
      borderRadius="xl"
      p={4}
      transition="box-shadow 0.2s"
      _hover={{ boxShadow: "card" }}
    >
      <Flex justify="space-between" align="flex-start" gap={3} wrap="wrap">
        <Box minW={0}>
          <HStack spacing={2}>
            <Icon as={FaHotel} color="brand.500" />
            <Text fontWeight="bold" fontSize="lg" noOfLines={1}>
              {order.hotelName}
            </Text>
          </HStack>
          <HStack spacing={1.5} color="gray.500" fontSize="sm" mt={1}>
            <Icon as={FaMapMarkerAlt} />
            <Text noOfLines={1}>{localizeAddress(order.address)}</Text>
          </HStack>
        </Box>
        <Tooltip label={status.hint} hasArrow placement="top">
          <Badge colorScheme={status.colorScheme} px={2.5} py={1} borderRadius="full" textTransform="none" fontSize="sm">
            {status.label}
          </Badge>
        </Tooltip>
      </Flex>

      <Flex mt={4} gap={6} wrap="wrap" align="center">
        <HStack spacing={2}>
          <Icon as={FaCalendarAlt} color="gray.400" />
          <Text fontSize="sm">
            {formatDate(order.checkIn)} → {formatDate(order.checkOut)}
            <Text as="span" color="gray.500">
              {" "}
              · {t("rooms.nights", { count: nights })}
            </Text>
          </Text>
        </HStack>
        <HStack spacing={2}>
          <Icon as={FaBed} color="gray.400" />
          <Text fontSize="sm">{t("rooms.number", { number: order.roomNumber })}</Text>
        </HStack>
      </Flex>

      <Flex mt={4} justify="space-between" align="center" gap={3} wrap="wrap">
        <Flex gap={2} wrap="wrap" align="center">
          <OrderOptions extras={order.extras ?? []} included={order.included ?? []} />
          <Text fontSize="xs" color="gray.400">
            {t("profile.orders.order", { id: order.orderId })}
          </Text>
        </Flex>
        <Text fontWeight="bold" fontSize="lg" color="brand.700">
          ${Number(order.overallPrice).toFixed(2)}
        </Text>
      </Flex>
    </Box>
  );
}

function UserOrders({ orderFilter, setOrderFilter, orders, loading, formatDate }) {
  const { t } = useTranslation();
  return (
  <Box>
    <ProfileToolbar
      filter={orderFilter}
      setFilter={setOrderFilter}
      sortOptions={SORT_OPTIONS.map((o) => ({ ...o, label: t(o.label) }))}
      searchPlaceholder={t("profile.orders.search")}
    />

    {loading ? (
      <Stack spacing={3}>
        {[0, 1].map((i) => (
          <Skeleton key={i} h="150px" borderRadius="xl" />
        ))}
      </Stack>
    ) : orders.length === 0 ? (
      orderFilter.search ? (
        <EmptyState
          title={t("profile.orders.noneMatch")}
          actionLabel={t("listing.clearSearch")}
          onAction={() => setOrderFilter((f) => ({ ...f, search: "", page: 1 }))}
        />
      ) : (
        <EmptyState
          icon={FaHotel}
          title={t("profile.orders.none")}
          description={t("profile.orders.noneText")}
          actionLabel={t("profile.orders.findHotel")}
          actionTo="/hotels"
        />
      )
    ) : (
      <Stack spacing={3}>
        {orders.map((o) => (
          <OrderCard key={o.orderId} order={o} formatDate={formatDate} />
        ))}
      </Stack>
    )}

    {!loading && <ProfilePager filter={orderFilter} setFilter={setOrderFilter} itemCount={orders.length} />}
  </Box>
  );
}

export default UserOrders;
