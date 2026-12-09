import { useEffect, useState } from "react";
import { Navigate, useSearchParams } from "react-router-dom";
import { Box, HStack, Icon, Tab, TabList, TabPanel, TabPanels, Tabs, Text, useDisclosure, useToast } from "@chakra-ui/react";
import { FaCommentDots, FaHome, FaSuitcase } from "react-icons/fa";
import { getCurrentUser, updateUser } from "../../services/auth";
import { fetchUserOrders } from "../../services/orders";
import { getUserComments } from "../../services/comments";
import { fetchUserApartments } from "../../services/apartments";
import ProfileCard from "../../components/profile/ProfileCard";
import ProfileEditForm from "../../components/profile/ProfileEditForm";
import UserOrders from "../../components/profile/UserOrders";
import UserComments from "../../components/profile/UserComments";
import UserApartments from "../../components/profile/UserApartments";
import { formatDate as formatLocalDate } from "../../i18n/names";
import { useTranslation } from "react-i18next";

const TABS = [
  { key: "bookings", label: "profile.tabs.bookings", icon: FaSuitcase },
  { key: "reviews", label: "profile.tabs.reviews", icon: FaCommentDots },
  { key: "apartments", label: "profile.tabs.apartments", icon: FaHome },
];

const PAGE_SIZE = 5;

const formatDate = (dateStr) => formatLocalDate(dateStr) || "—";

/** Loads a paged list whenever its filter changes; ignores responses of outdated requests. */
function usePagedList(fetcher, filter) {
  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    fetcher(filter)
      .then((data) => !cancelled && setItems(data || []))
      .catch(() => !cancelled && setItems([]))
      .finally(() => !cancelled && setLoading(false));
    return () => {
      cancelled = true;
    };
  }, [fetcher, filter]);

  return [items, loading];
}

function Profile() {
  const { t } = useTranslation();
  const [user, setUser] = useState(() => getCurrentUser());
  const editModal = useDisclosure();
  const toast = useToast();

  // ?tab=reviews etc. lets other pages link straight to a tab.
  const [searchParams, setSearchParams] = useSearchParams();
  const tabIndex = Math.max(0, TABS.findIndex((tab) => tab.key === searchParams.get("tab")));

  const [orderFilter, setOrderFilter] = useState({
    search: "",
    sortItem: "date",
    sortOrder: "desc",
    page: 1,
    itemsCount: PAGE_SIZE,
  });
  const [commentFilter, setCommentFilter] = useState({
    search: "",
    sortItem: "date",
    sortOrder: "desc",
    page: 1,
    itemsCount: PAGE_SIZE,
  });
  const [aptFilter, setAptFilter] = useState({
    search: "",
    sortItem: "id",
    sortOrder: "desc",
    countries: [],
    page: 1,
    itemsCount: 4,
  });

  const [orders, ordersLoading] = usePagedList(fetchUserOrders, orderFilter);
  const [comments, commentsLoading] = usePagedList(getUserComments, commentFilter);
  const [apartments, apartmentsLoading] = usePagedList(fetchUserApartments, aptFilter);

  if (!user) return <Navigate to="/login" replace state={{ from: "/profile" }} />;

  const handleSave = async (formData) => {
    const data = new FormData();
    data.append("Email", formData.email);
    data.append("PhoneNumber", formData.phoneNumber);
    data.append("FirstName", formData.firstName);
    data.append("LastName", formData.lastName);
    if (formData.image) data.append("Image", formData.image);

    // Throws with the server's message; the modal shows it and stays open.
    const updated = await updateUser(data);
    setUser(updated);
    toast({ title: t("profile.updated"), status: "success", duration: 3000, isClosable: true });
  };

  return (
    <Box maxW="6xl" mx="auto" px={{ base: 4, md: 8 }} py={{ base: 6, md: 10 }}>
      <ProfileCard user={user} onEdit={editModal.onOpen} formatDate={formatDate} />

      <Box mt={8} bg="white" borderRadius="card" boxShadow="card" p={{ base: 3, md: 6 }}>
        <Tabs
          index={tabIndex}
          onChange={(i) => setSearchParams({ tab: TABS[i].key }, { replace: true })}
          variant="soft-rounded"
          isLazy
        >
          <TabList overflowX="auto" pb={2} gap={1}>
            {TABS.map((tab) => (
              <Tab key={tab.key} flexShrink={0}>
                <HStack spacing={2}>
                  <Icon as={tab.icon} />
                  <Text>{t(tab.label)}</Text>
                </HStack>
              </Tab>
            ))}
          </TabList>
          <TabPanels>
            <TabPanel px={0}>
              <UserOrders
                orderFilter={orderFilter}
                setOrderFilter={setOrderFilter}
                orders={orders}
                loading={ordersLoading}
                formatDate={formatDate}
              />
            </TabPanel>
            <TabPanel px={0}>
              <UserComments
                commentFilter={commentFilter}
                setCommentFilter={setCommentFilter}
                comments={comments}
                loading={commentsLoading}
                formatDate={formatDate}
              />
            </TabPanel>
            <TabPanel px={0}>
              <UserApartments
                aptFilter={aptFilter}
                setAptFilter={setAptFilter}
                apartments={apartments}
                loading={apartmentsLoading}
              />
            </TabPanel>
          </TabPanels>
        </Tabs>
      </Box>

      <ProfileEditForm user={user} isOpen={editModal.isOpen} onClose={editModal.onClose} onSave={handleSave} />
    </Box>
  );
}

export default Profile;
