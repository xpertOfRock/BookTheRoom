import { useState } from "react";
import { Avatar, Badge, Box, Button, Flex, HStack, Icon, Text, Tooltip } from "@chakra-ui/react";
import { FaStar } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { scoreColor, scoreLabel, timeAgo } from "./scoreLabels";
import { currentLocale } from "../../i18n";

const LONG_REVIEW = 280;

/** One review: author, relative date, 1–10 score with a word label and expandable text. */
function Comment({ username, description, createdAt, isCurrentUser, userScore }) {
  const { t } = useTranslation();
  const [expanded, setExpanded] = useState(false);
  const isLong = (description?.length ?? 0) > LONG_REVIEW;
  const hasScore = userScore !== undefined && userScore !== null && userScore > 0;

  return (
    <Box
      p={4}
      borderRadius="xl"
      borderWidth="1px"
      borderColor={isCurrentUser ? "brand.200" : "gray.100"}
      bg={isCurrentUser ? "brand.50" : "white"}
    >
      <Flex align="center" gap={3} mb={2}>
        <Avatar size="sm" name={username} />
        <Box flex="1" minW={0}>
          <HStack spacing={2}>
            <Text fontWeight="semibold" noOfLines={1}>
              {username}
            </Text>
            {isCurrentUser && (
              <Badge colorScheme="brand" borderRadius="full" px={2} textTransform="none">
                {t("comments.you")}
              </Badge>
            )}
          </HStack>
          <Tooltip label={new Date(createdAt).toLocaleString(currentLocale())} hasArrow openDelay={400}>
            <Text fontSize="xs" color="gray.500" w="fit-content">
              {timeAgo(createdAt)}
            </Text>
          </Tooltip>
        </Box>
        {hasScore && (
          <HStack
            spacing={1}
            px={2}
            py={1}
            borderRadius="lg"
            bg={`${scoreColor(userScore)}.50`}
            color={`${scoreColor(userScore)}.700`}
            flexShrink={0}
            aria-label={t("comments.scoreOf10", { score: userScore })}
          >
            <Icon as={FaStar} boxSize={3} color="accent.400" />
            <Text fontWeight="bold" fontSize="sm">
              {userScore}/10
            </Text>
            <Text fontSize="xs" display={{ base: "none", sm: "block" }}>
              · {scoreLabel(userScore)}
            </Text>
          </HStack>
        )}
      </Flex>

      <Text color="gray.700" whiteSpace="pre-wrap" wordBreak="break-word" noOfLines={isLong && !expanded ? 4 : undefined}>
        {description}
      </Text>
      {isLong && (
        <Button variant="link" size="sm" mt={1} onClick={() => setExpanded((v) => !v)}>
          {expanded ? t("listing.showLess") : t("comments.readMore")}
        </Button>
      )}
    </Box>
  );
}

export default Comment;
