import { Button, Flex, Heading, Icon, Text } from "@chakra-ui/react";
import { Link as RouterLink } from "react-router-dom";
import { FaSearch } from "react-icons/fa";

// Friendly "nothing here" block with an optional action: a callback (onAction)
// or a link (actionTo), e.g. "Reset filters" or "Find a hotel".
function EmptyState({ icon = FaSearch, title, description, actionLabel, onAction, actionTo }) {
  return (
    <Flex
      direction="column"
      align="center"
      textAlign="center"
      py={16}
      px={6}
      bg="white"
      borderRadius="card"
      borderWidth="1px"
      borderStyle="dashed"
      borderColor="brand.200"
    >
      <Flex boxSize={16} borderRadius="full" bg="brand.50" align="center" justify="center" mb={4}>
        <Icon as={icon} boxSize={7} color="brand.400" />
      </Flex>
      <Heading size="md" mb={2}>
        {title}
      </Heading>
      {description && (
        <Text color="gray.500" maxW="md">
          {description}
        </Text>
      )}
      {actionLabel && actionTo && (
        <Button mt={6} as={RouterLink} to={actionTo}>
          {actionLabel}
        </Button>
      )}
      {actionLabel && onAction && !actionTo && (
        <Button mt={6} variant="outline" onClick={onAction}>
          {actionLabel}
        </Button>
      )}
    </Flex>
  );
}

export default EmptyState;
