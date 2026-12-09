import { useEffect } from "react";
import { Link as RouterLink, useLocation, useNavigate } from "react-router-dom";
import { Box, Button, Flex, Heading, Icon, Stack } from "@chakra-ui/react";
import { useTranslation } from "react-i18next";

/** Shared layout for the checkout result pages (success / fail / pending). */
function CheckoutResult({ icon, color, title, children, actions }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const location = useLocation();

  // These pages only make sense right after a checkout.
  useEffect(() => {
    if (!location.state) navigate("/", { replace: true });
  }, [location.state, navigate]);

  return (
    <Flex justify="center" px={4} py={{ base: 12, md: 20 }}>
      <Box
        w="full"
        maxW="lg"
        bg="white"
        borderRadius="2xl"
        boxShadow="xl"
        overflow="hidden"
        textAlign="center"
      >
        <Box h="6px" bg={`${color}.400`} />
        <Stack spacing={4} align="center" p={{ base: 8, md: 10 }}>
          <Flex boxSize={20} borderRadius="full" bg={`${color}.50`} align="center" justify="center">
            <Icon as={icon} boxSize={10} color={`${color}.500`} />
          </Flex>
          <Heading size="lg">{title}</Heading>
          <Box color="gray.600">{children}</Box>
          <Stack direction={{ base: "column", sm: "row" }} spacing={3} pt={4} w={{ base: "full", sm: "auto" }}>
            {actions.map((a) => (
              <Button key={a.to} as={RouterLink} to={a.to} variant={a.primary ? "solid" : "outline"}>
                {t(a.label)}
              </Button>
            ))}
          </Stack>
        </Stack>
      </Box>
    </Flex>
  );
}

export default CheckoutResult;
