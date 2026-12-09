import { Button, Flex, Heading, HStack, Text } from "@chakra-ui/react";
import { Link as RouterLink } from "react-router-dom";
import { useTranslation } from "react-i18next";

function NotFound() {
  const { t } = useTranslation();
  return (
    <Flex direction="column" align="center" justify="center" textAlign="center" py={24} px={6}>
      <Text
        fontSize={{ base: "6xl", md: "8xl" }}
        fontWeight="extrabold"
        bgGradient="linear(to-r, brand.600, accent.500)"
        bgClip="text"
        lineHeight="1"
      >
        404
      </Text>
      <Heading size="lg" mt={4}>
        {t("notFound.title")}
      </Heading>
      <Text color="gray.500" mt={2} maxW="md">
        {t("notFound.text")}
      </Text>
      <HStack spacing={3} mt={8}>
        <Button as={RouterLink} to="/">
          {t("checkout.goHome")}
        </Button>
        <Button as={RouterLink} to="/hotels" variant="outline">
          {t("home.browseHotels")}
        </Button>
      </HStack>
    </Flex>
  );
}

export default NotFound;
