import { useEffect, useState } from "react";
import { Link as RouterLink } from "react-router-dom";
import { Avatar, Box, Flex, Icon, SkeletonText, Text } from "@chakra-ui/react";
import { FaChevronRight } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { getCurrentUserId, getUserById } from "../../services/auth";

// One conversation in the owner's list: guest avatar, name and a link to the chat.
function ChatCard({ chat }) {
  const { t } = useTranslation();
  const [otherUser, setOtherUser] = useState(null);
  const currentUserId = getCurrentUserId();
  const userId = chat.usersId?.find((id) => id !== currentUserId);

  useEffect(() => {
    if (!userId) return;
    getUserById(userId).then((u) => setOtherUser(u || null));
  }, [userId]);

  const name = otherUser
    ? `${otherUser.firstName ?? ""} ${otherUser.lastName ?? ""}`.trim() || otherUser.userName
    : null;
  // The apartment endpoint returns chats without their messages, so the count is optional.
  const messageCount = Array.isArray(chat.messages) ? chat.messages.length : null;

  return (
    <Flex
      as={RouterLink}
      to={`/apartments/${chat.apartmentId}/chats/${chat.id}`}
      role="group"
      align="center"
      gap={3}
      p={3}
      borderRadius="xl"
      _hover={{ bg: "brand.50" }}
      transition="background 0.15s"
    >
      <Avatar size="sm" name={name ?? undefined} src={otherUser?.image} />
      <Box flex="1" minW={0}>
        {name ? (
          <Text fontWeight="semibold" noOfLines={1}>
            {name}
          </Text>
        ) : (
          <SkeletonText noOfLines={1} skeletonHeight={3} w="120px" />
        )}
        <Text fontSize="sm" color="gray.500">
          {messageCount === null
            ? t("chat.open")
            : messageCount > 0
              ? t("chat.messages", { count: messageCount })
              : t("chat.noMessages")}
        </Text>
      </Box>
      <Icon as={FaChevronRight} color="gray.400" _groupHover={{ color: "brand.500" }} />
    </Flex>
  );
}

export default ChatCard;
