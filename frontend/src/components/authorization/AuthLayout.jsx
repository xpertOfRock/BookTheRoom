import { Box, Flex, Grid, Heading, HStack, Icon, Stack, Text } from "@chakra-ui/react";
import { Link as RouterLink } from "react-router-dom";
import { FaCheckCircle, FaHotel } from "react-icons/fa";
import { useTranslation } from "react-i18next";

const BENEFITS = ["auth.benefits.book", "auth.benefits.chat", "auth.benefits.oneplace"];

/** Shared frame for login / register / password reset: form on the left, brand panel on the right. */
function AuthLayout({ title, subtitle, children }) {
  const { t } = useTranslation();
  return (
    <Flex minH="calc(100vh - 64px)" align="center" justify="center" px={4} py={{ base: 8, md: 12 }}>
      <Grid
        w="full"
        maxW="4xl"
        templateColumns={{ base: "1fr", md: "minmax(0, 1fr) minmax(0, 0.9fr)" }}
        bg="white"
        borderRadius="2xl"
        boxShadow="xl"
        overflow="hidden"
      >
        <Box p={{ base: 6, md: 10 }}>
          <HStack as={RouterLink} to="/" spacing={2} mb={8} w="fit-content">
            <Flex boxSize={8} borderRadius="lg" bg="accent.500" color="white" align="center" justify="center">
              <Icon as={FaHotel} boxSize={4} />
            </Flex>
            <Text fontWeight="extrabold" fontSize="lg">
              BookTheRoom
            </Text>
          </HStack>
          <Heading size="lg">{title}</Heading>
          {subtitle && (
            <Text color="gray.500" mt={2}>
              {subtitle}
            </Text>
          )}
          <Box mt={8}>{children}</Box>
        </Box>

        <Flex
          display={{ base: "none", md: "flex" }}
          direction="column"
          justify="center"
          p={10}
          color="white"
          bgGradient="linear(150deg, brand.800, brand.600 60%, accent.500)"
          position="relative"
          overflow="hidden"
        >
          <Box position="absolute" top="-80px" right="-80px" boxSize="260px" borderRadius="full" bg="whiteAlpha.100" />
          <Box position="absolute" bottom="-100px" left="-60px" boxSize="240px" borderRadius="full" bg="whiteAlpha.100" />
          <Heading size="md" mb={6} position="relative">
            {t("auth.panelTitle")}
          </Heading>
          <Stack spacing={4} position="relative">
            {BENEFITS.map((b) => (
              <HStack key={b} spacing={3} align="flex-start">
                <Icon as={FaCheckCircle} mt={1} color="accent.200" />
                <Text color="whiteAlpha.900">{t(b)}</Text>
              </HStack>
            ))}
          </Stack>
        </Flex>
      </Grid>
    </Flex>
  );
}

export default AuthLayout;
