import { Navigate, NavLink, Outlet, useLocation } from "react-router-dom";
import { Badge, Box, Flex, Grid, HStack, Icon, Link, Stack, Text } from "@chakra-ui/react";
import { FaBalanceScale, FaChartPie, FaHotel, FaLock } from "react-icons/fa";
import { isAdmin, isAuthorized } from "../../services/auth";
import { useTranslation } from "react-i18next";
import EmptyState from "../../components/ui/EmptyState";

const NAV = [
  { to: "/admin", label: "admin.nav.overview", icon: FaChartPie, end: true },
  { to: "/admin/hotels", label: "admin.nav.hotels", icon: FaHotel },
  { to: "/admin/consistency", label: "admin.nav.consistency", icon: FaBalanceScale },
];

/** Admin area shell: access guard + sidebar navigation. */
function AdminLayout() {
  const { t } = useTranslation();
  const location = useLocation();

  if (!isAuthorized()) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  }

  // The API also checks the admin role on every request; this only gives a friendly message.
  if (!isAdmin()) {
    return (
      <Box maxW="xl" mx="auto" py={20} px={4}>
        <EmptyState
          icon={FaLock}
          title={t("admin.onlyAdmins")}
          description={t("admin.noAccess")}
          actionLabel={t("checkout.goHome")}
          actionTo="/"
        />
      </Box>
    );
  }

  return (
    <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={{ base: 6, md: 8 }}>
      <Grid templateColumns={{ base: "minmax(0, 1fr)", lg: "220px minmax(0, 1fr)" }} gap={8} alignItems="start">
        <Box position={{ lg: "sticky" }} top="88px">
          <HStack mb={4} spacing={2}>
            <Text fontWeight="extrabold" fontSize="lg">
              {t("nav.adminPanel")}
            </Text>
            <Badge colorScheme="accent" borderRadius="full" px={2}>
              {t("profile.role.admin")}
            </Badge>
          </HStack>
          <Stack direction={{ base: "row", lg: "column" }} spacing={1} overflowX="auto">
            {NAV.map((item) => (
              <Link
                key={item.to}
                as={NavLink}
                to={item.to}
                end={item.end}
                px={3}
                py={2.5}
                borderRadius="lg"
                color="gray.600"
                fontWeight="medium"
                whiteSpace="nowrap"
                _hover={{ bg: "brand.50", color: "brand.700", textDecoration: "none" }}
                _activeLink={{ bg: "brand.600", color: "white" }}
              >
                <Flex align="center" gap={3}>
                  <Icon as={item.icon} />
                  {t(item.label)}
                </Flex>
              </Link>
            ))}
          </Stack>
        </Box>

        <Box minW={0}>
          <Outlet />
        </Box>
      </Grid>
    </Box>
  );
}

export default AdminLayout;
