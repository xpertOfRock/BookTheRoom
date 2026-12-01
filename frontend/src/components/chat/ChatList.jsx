import { Badge, Box, Heading, HStack, Stack, Text } from "@chakra-ui/react";
import ChatCard from "./ChatCard";

// Owner's conversations with guests on the apartment page.
function ChatList({ chats }) {
  return (
    <Box bg="white" borderRadius="card" boxShadow="card" p={5} mt={6}>
      <HStack mb={3} spacing={2}>
        <Heading size="md">Messages from guests</Heading>
        {chats.length > 0 && (
          <Badge colorScheme="brand" borderRadius="full" px={2}>
            {chats.length}
          </Badge>
        )}
      </HStack>
      {chats.length === 0 ? (
        <Text color="gray.500" fontSize="sm">
          No one has written yet. Guests can message you from this page.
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
