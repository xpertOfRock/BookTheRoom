import {
  Avatar,
  Box,
  Button,
  Divider,
  Drawer,
  DrawerBody,
  DrawerCloseButton,
  DrawerContent,
  DrawerHeader,
  DrawerOverlay,
  Flex,
  HStack,
  Icon,
  IconButton,
  Link,
  Menu,
  MenuButton,
  MenuDivider,
  MenuItem,
  MenuList,
  Stack,
  Text,
  useDisclosure,
} from "@chakra-ui/react";
import { HamburgerIcon } from "@chakra-ui/icons";
import { Link as RouterLink, NavLink, useNavigate } from "react-router-dom";
import { useEffect, useState } from "react";
import { FaHotel, FaUser, FaSignOutAlt, FaPlus, FaChevronDown, FaTools } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import LanguageSwitcher from "./ui/LanguageSwitcher";
import { getCurrentToken, getCurrentUser, logout, refreshToken, USER_UPDATED_EVENT } from "../services/auth";

const NAV_LINKS = [
  { to: "/", label: "nav.home", end: true },
  { to: "/hotels", label: "nav.hotels" },
  { to: "/apartments", label: "nav.apartments" },
  { to: "/faq", label: "nav.faq" },
  { to: "/support", label: "nav.support" },
];

function NavItem({ to, label, end, onClick }) {
  const { t } = useTranslation();
  return (
    <Link
      as={NavLink}
      to={to}
      end={end}
      onClick={onClick}
      px={3}
      py={2}
      borderRadius="lg"
      fontWeight="medium"
      color="whiteAlpha.800"
      _hover={{ color: "white", bg: "whiteAlpha.100", textDecoration: "none" }}
      _activeLink={{ color: "white", bg: "whiteAlpha.200" }}
    >
      {t(label)}
    </Link>
  );
}

function Navbar() {
  const { t } = useTranslation();
  const drawer = useDisclosure();
  const [user, setUser] = useState(null);
  const navigate = useNavigate();

  useEffect(() => {
    const readUser = () => {
      const token = getCurrentToken();
      const currentUser = getCurrentUser();
      setUser(token && currentUser ? currentUser : null);
    };
    readUser();
    // Profile edits update the avatar and name here without a page reload.
    window.addEventListener(USER_UPDATED_EVENT, readUser);
    return () => window.removeEventListener(USER_UPDATED_EVENT, readUser);
  }, []);

  const isAuthenticated = Boolean(user);

  // Keep the session alive while the tab is open (access tokens are short-lived).
  useEffect(() => {
    if (!isAuthenticated) return undefined;
    const interval = setInterval(() => refreshToken(), 10 * 60 * 1000);
    return () => clearInterval(interval);
  }, [isAuthenticated]);

  const handleLogout = async () => {
    try {
      await logout();
    } catch (error) {
      console.error("Logout failed", error);
    } finally {
      setUser(null);
      drawer.onClose();
      navigate("/");
      window.location.reload();
    }
  };

  const fullName = user ? `${user.firstName ?? ""} ${user.lastName ?? ""}`.trim() || user.userName : "";

  return (
    <Box
      position="sticky"
      top={0}
      zIndex="sticky"
      bg="rgba(40, 25, 79, 0.92)"
      backdropFilter="saturate(180%) blur(10px)"
      boxShadow="0 1px 0 rgba(255,255,255,0.06)"
    >
      <Flex maxW="7xl" mx="auto" h={16} px={{ base: 4, md: 8 }} align="center" justify="space-between">
        <HStack spacing={8}>
          <HStack as={RouterLink} to="/" spacing={2} color="white" _hover={{ opacity: 0.9 }}>
            <Flex boxSize={8} borderRadius="lg" bg="accent.500" align="center" justify="center">
              <Icon as={FaHotel} boxSize={4} />
            </Flex>
            <Text fontWeight="extrabold" fontSize="lg" letterSpacing="-0.02em">
              BookTheRoom
            </Text>
          </HStack>

          <HStack as="nav" spacing={1} display={{ base: "none", md: "flex" }}>
            {NAV_LINKS.map((link) => (
              <NavItem key={link.to} {...link} />
            ))}
          </HStack>
        </HStack>

        <HStack spacing={2}>
          <LanguageSwitcher />
          {isAuthenticated ? (
            <Menu placement="bottom-end">
              <MenuButton
                as={Button}
                variant="ghost"
                color="white"
                _hover={{ bg: "whiteAlpha.100" }}
                _active={{ bg: "whiteAlpha.200" }}
                rightIcon={<FaChevronDown />}
                px={2}
                display={{ base: "none", md: "inline-flex" }}
              >
                <HStack spacing={2}>
                  <Avatar size="sm" name={fullName} src={user.image} />
                  <Text fontWeight="medium" maxW="140px" noOfLines={1}>
                    {user.firstName || user.userName}
                  </Text>
                </HStack>
              </MenuButton>
              <MenuList>
                <Box px={3} py={2}>
                  <Text fontWeight="semibold">{fullName}</Text>
                  <Text fontSize="sm" color="gray.500">
                    {user.email}
                  </Text>
                </Box>
                <MenuDivider />
                <MenuItem icon={<FaUser />} as={RouterLink} to="/profile">
                  {t("nav.profileAndBookings")}
                </MenuItem>
                <MenuItem icon={<FaPlus />} as={RouterLink} to="/apartments/create">
                  {t("nav.listApartment")}
                </MenuItem>
                {user.role === "admin" && (
                  <MenuItem icon={<FaTools />} as={RouterLink} to="/admin" fontWeight="semibold" color="brand.600">
                    {t("nav.adminPanel")}
                  </MenuItem>
                )}
                <MenuDivider />
                <MenuItem icon={<FaSignOutAlt />} color="red.500" onClick={handleLogout}>
                  {t("nav.logout")}
                </MenuItem>
              </MenuList>
            </Menu>
          ) : (
            <HStack spacing={2} display={{ base: "none", md: "flex" }}>
              <Button
                as={RouterLink}
                to="/login"
                variant="ghost"
                color="white"
                _hover={{ bg: "whiteAlpha.100" }}
              >
                {t("nav.login")}
              </Button>
              <Button as={RouterLink} to="/register" colorScheme="accent">
                {t("nav.signup")}
              </Button>
            </HStack>
          )}

          <IconButton
            display={{ base: "inline-flex", md: "none" }}
            icon={<HamburgerIcon boxSize={5} />}
            aria-label={t("nav.openMenu")}
            variant="ghost"
            color="white"
            _hover={{ bg: "whiteAlpha.100" }}
            onClick={drawer.onOpen}
          />
        </HStack>
      </Flex>

      {/* Mobile menu */}
      <Drawer isOpen={drawer.isOpen} placement="right" onClose={drawer.onClose}>
        <DrawerOverlay />
        <DrawerContent bg="brand.900" color="white">
          <DrawerCloseButton />
          <DrawerHeader>
            {isAuthenticated ? (
              <HStack spacing={3}>
                <Avatar size="md" name={fullName} src={user.image} />
                <Box>
                  <Text fontSize="md">{fullName}</Text>
                  <Text fontSize="sm" fontWeight="normal" color="whiteAlpha.700">
                    {user.email}
                  </Text>
                </Box>
              </HStack>
            ) : (
              t("nav.menu")
            )}
          </DrawerHeader>
          <DrawerBody>
            <Stack as="nav" spacing={1}>
              {NAV_LINKS.map((link) => (
                <NavItem key={link.to} {...link} onClick={drawer.onClose} />
              ))}
            </Stack>
            <Divider my={4} borderColor="whiteAlpha.300" />
            {isAuthenticated ? (
              <Stack spacing={2}>
                <Button as={RouterLink} to="/profile" leftIcon={<FaUser />} onClick={drawer.onClose}>
                  {t("nav.profileAndBookings")}
                </Button>
                {user.role === "admin" && (
                  <Button as={RouterLink} to="/admin" leftIcon={<FaTools />} colorScheme="accent" onClick={drawer.onClose}>
                    {t("nav.adminPanel")}
                  </Button>
                )}
                <Button variant="outline" color="white" leftIcon={<FaSignOutAlt />} onClick={handleLogout}>
                  {t("nav.logout")}
                </Button>
              </Stack>
            ) : (
              <Stack spacing={2}>
                <Button as={RouterLink} to="/register" colorScheme="accent" onClick={drawer.onClose}>
                  {t("nav.signup")}
                </Button>
                <Button as={RouterLink} to="/login" variant="outline" color="white" onClick={drawer.onClose}>
                  {t("nav.login")}
                </Button>
              </Stack>
            )}
          </DrawerBody>
        </DrawerContent>
      </Drawer>
    </Box>
  );
}

export default Navbar;
