import { Badge, Box, Heading, HStack, Stack, Text } from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import ChatCard from "./ChatCard";

// Owner's conversations with guests on the apartment page.
function ChatList({ chats }) {
  const { t } = useTranslation();
  return (
    <Box bg="white" borderRadius="card" boxShadow="card" p={5} mt={6}>
      <HStack mb={3} spacing={2}>
        <Heading size="md">{t("chat.fromGuests")}</Heading>
        {chats.length > 0 && (
          <Badge colorScheme="brand" borderRadius="full" px={2}>
            {chats.length}
          </Badge>
        )}
      </HStack>
      {chats.length === 0 ? (
        <Text color="gray.500" fontSize="sm">
          {t("chat.noOneYet")}
        </Text>
      ) : (
        <Stack spacing={1}>
          {chats.map((chat) => (
            <ChatCard key={chat.id} chat={chat} />
          ))}
        </Stack>
      )}
    </Box>
  );
}

export default ChatList;
