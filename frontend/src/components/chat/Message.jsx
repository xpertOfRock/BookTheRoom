import { Box, Text } from "@chakra-ui/react";
import { currentLocale } from "../../i18n";
import LinkifiedText from "./LinkifiedText";
import MessageAttachments from "./MessageAttachments";

const formatTime = (date) =>
  date ? new Date(date).toLocaleTimeString(currentLocale(), { hour: "2-digit", minute: "2-digit" }) : "";

/**
 * Chat bubble. Consecutive messages from the same author are grouped:
 * only the first one shows the author's name and gets a "tail" corner.
 * Web addresses in the text become links; attached photos and documents are shown above the text.
 */
function Message({ message, chatId, isOwn, isFirstInGroup = true }) {
  return (
    <Box
      alignSelf={isOwn ? "flex-end" : "flex-start"}
      maxW={{ base: "85%", md: "70%" }}
      mt={isFirstInGroup ? 3 : 0.5}
    >
      {!isOwn && isFirstInGroup && (
        <Text fontSize="xs" color="gray.500" fontWeight="semibold" mb={1} ml={3}>
          {message.userName}
        </Text>
      )}
      <Box
        bg={isOwn ? "brand.500" : "white"}
        color={isOwn ? "white" : "gray.800"}
        borderWidth={isOwn ? 0 : "1px"}
        borderColor="gray.100"
        px={3.5}
        py={2}
        borderRadius="2xl"
        borderTopRightRadius={isOwn && isFirstInGroup ? "md" : "2xl"}
        borderTopLeftRadius={!isOwn && isFirstInGroup ? "md" : "2xl"}
        boxShadow="sm"
      >
        <MessageAttachments chatId={chatId} attachments={message.attachments} isOwn={isOwn} />
        {message.message && (
          <Text whiteSpace="pre-wrap" wordBreak="break-word">
            <LinkifiedText text={message.message} linkColor={isOwn ? "white" : "brand.600"} />
          </Text>
        )}
        <Text fontSize="2xs" mt={0.5} textAlign="right" opacity={0.7}>
          {formatTime(message.createdAt)}
        </Text>
      </Box>
    </Box>
  );
}

export default Message;
