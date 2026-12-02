import { useMemo, useState } from "react";
import { Link as RouterLink, useLocation } from "react-router-dom";
import {
  Badge,
  Box,
  Button,
  Flex,
  Heading,
  HStack,
  Progress,
  Select,
  Stack,
  Text,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaCommentDots, FaPen } from "react-icons/fa";
import CreateCommentForm from "../comment/CreateCommentForm";
import Comment from "../comment/Comment";
import EmptyState from "../ui/EmptyState";
import { scoreColor, scoreLabel } from "../comment/scoreLabels";
import { isAuthorized } from "../../services/auth";

const PAGE = 5;

// Score buckets for the distribution bars (1–10 scale).
const BUCKETS = [
  { label: "Excellent", min: 9, max: 10 },
  { label: "Very good", min: 7, max: 8 },
  { label: "Okay", min: 5, max: 6 },
  { label: "Poor", min: 3, max: 4 },
  { label: "Terrible", min: 1, max: 2 },
];

const FILTERS = [
  { key: "all", label: "All" },
  { key: "rated", label: "With score" },
  { key: "mine", label: "Mine" },
];

/** Reviews of a hotel or an apartment: summary, distribution, filters, write form and the list. */
function CommentsSection({ property, hasRatedComments, currentUserId, onAddComment, propertyType }) {
  const location = useLocation();
  const [sort, setSort] = useState("newest");
  const [filter, setFilter] = useState("all");
  const [bucket, setBucket] = useState(null);
  const [visible, setVisible] = useState(PAGE);
  const [writing, setWriting] = useState(false);

  const propertyLabel = propertyType === 1 ? "hotel" : "apartment";
  const all = useMemo(() => property.comments ?? [], [property.comments]);
  const scored = all.filter((c) => c.userScore > 0);
  const average = scored.length ? scored.reduce((s, c) => s + c.userScore, 0) / scored.length : 0;
  // Computed here so it also works for apartments (that page always passed false).
  const alreadyRated = hasRatedComments || all.some((c) => c.userId === currentUserId && c.userScore > 0);

  const list = useMemo(() => {
    let items = [...all];
    if (filter === "rated") items = items.filter((c) => c.userScore > 0);
    if (filter === "mine") items = items.filter((c) => c.userId === currentUserId);
    if (bucket) items = items.filter((c) => c.userScore >= bucket.min && c.userScore <= bucket.max);

    const byDate = (a, b) => new Date(b.createdAt) - new Date(a.createdAt);
    const sorters = {
      newest: byDate,
      oldest: (a, b) => -byDate(a, b),
      highest: (a, b) => (b.userScore ?? 0) - (a.userScore ?? 0) || byDate(a, b),
      lowest: (a, b) => (a.userScore || 11) - (b.userScore || 11) || byDate(a, b),
    };
    return items.sort(sorters[sort]);
  }, [all, filter, bucket, sort, currentUserId]);

  const resetFilters = () => {
    setFilter("all");
    setBucket(null);
  };

  return (
    <Box w="full" bg="white" borderRadius="card" boxShadow="card" p={{ base: 4, md: 6 }}>
      <Flex justify="space-between" align="center" gap={3} mb={5} wrap="wrap">
        <HStack spacing={2}>
          <Heading size="md">Guest reviews</Heading>
          <Badge colorScheme="gray" borderRadius="full" px={2}>
            {all.length}
          </Badge>
        </HStack>
        {!writing &&
          (isAuthorized() ? (
            <Button size="sm" leftIcon={<FaPen />} onClick={() => setWriting(true)}>
              Write a review
            </Button>
          ) : (
            <Button as={RouterLink} to="/login" state={{ from: location.pathname }} size="sm" variant="outline">
              Log in to write a review
            </Button>
          ))}
      </Flex>

      {/* Summary */}
      {scored.length > 0 && (
        <Flex gap={5} mb={6} direction={{ base: "column", sm: "row" }} align={{ sm: "center" }}>
          <Flex direction="column" align="center" justify="center" minW="110px" py={3} px={4} borderRadius="xl" bg={`${scoreColor(average)}.50`}>
            <Text fontSize="3xl" fontWeight="extrabold" lineHeight="1" color={`${scoreColor(average)}.700`}>
              {average.toFixed(1)}
            </Text>
            <Text fontSize="xs" color="gray.500">
              out of 10
            </Text>
            <Text fontSize="sm" fontWeight="semibold" mt={1}>
              {scoreLabel(Math.round(average))}
            </Text>
          </Flex>
          <Stack spacing={1} flex="1">
            {BUCKETS.map((b) => {
              const count = scored.filter((c) => c.userScore >= b.min && c.userScore <= b.max).length;
              const active = bucket?.label === b.label;
              return (
                <HStack
                  key={b.label}
                  as="button"
                  type="button"
                  spacing={3}
                  onClick={() => setBucket(active ? null : b)}
                  isDisabled={!count}
                  opacity={count ? 1 : 0.5}
                  cursor={count ? "pointer" : "default"}
                  borderRadius="md"
                  px={1}
                  bg={active ? "brand.50" : "transparent"}
                  _hover={count ? { bg: "gray.50" } : undefined}
                  aria-pressed={active}
                  aria-label={`Show ${b.label} reviews`}
                >
                  <Text fontSize="xs" w="70px" textAlign="left" color="gray.600">
                    {b.label}
                  </Text>
                  <Progress value={(count / scored.length) * 100} size="sm" colorScheme="accent" borderRadius="full" flex="1" />
                  <Text fontSize="xs" w="20px" textAlign="right" color="gray.500">
                    {count}
                  </Text>
                </HStack>
              );
            })}
          </Stack>
        </Flex>
      )}

      {writing && (
        <Box mb={6}>
          <CreateCommentForm
            propertyId={property.id}
            hasRatedComments={alreadyRated}
            onAddComment={onAddComment}
            propertyType={propertyType}
            propertyLabel={propertyLabel}
            onCancel={() => setWriting(false)}
          />
        </Box>
      )}

      {all.length > 0 && (
        <Flex gap={3} mb={4} justify="space-between" align="center" wrap="wrap">
          <Wrap spacing={2}>
            {FILTERS.filter((f) => f.key !== "mine" || currentUserId).map((f) => (
              <WrapItem key={f.key}>
                <Button
                  size="xs"
                  borderRadius="full"
                  variant={filter === f.key ? "solid" : "outline"}
                  onClick={() => {
                    setFilter(f.key);
                    setVisible(PAGE);
                  }}
                >
                  {f.label}
                </Button>
              </WrapItem>
            ))}
            {bucket && (
              <WrapItem>
                <Button size="xs" borderRadius="full" variant="subtle" colorScheme="accent" onClick={() => setBucket(null)}>
                  {bucket.label} ✕
                </Button>
              </WrapItem>
            )}
          </Wrap>
          <Select size="sm" maxW="170px" borderRadius="md" value={sort} onChange={(e) => setSort(e.target.value)} aria-label="Sort reviews">
            <option value="newest">Newest first</option>
            <option value="oldest">Oldest first</option>
            <option value="highest">Highest score</option>
            <option value="lowest">Lowest score</option>
          </Select>
        </Flex>
      )}

      {all.length === 0 ? (
        <EmptyState
          icon={FaCommentDots}
          title="No reviews yet"
          description={`Stayed at this ${propertyLabel}? Be the first to share your experience.`}
        />
      ) : list.length === 0 ? (
        <EmptyState title="No reviews match the filter" actionLabel="Show all reviews" onAction={resetFilters} />
      ) : (
        <Stack spacing={3}>
          {list.slice(0, visible).map((comment) => (
            <Comment
              key={comment.id}
              username={comment.username}
              description={comment.description}
              createdAt={comment.createdAt}
              isCurrentUser={currentUserId === comment.userId}
              userScore={comment.userScore}
            />
          ))}
          {list.length > visible && (
            <Button variant="outline" onClick={() => setVisible((v) => v + PAGE)}>
              Show more reviews ({list.length - visible} left)
            </Button>
          )}
        </Stack>
      )}
    </Box>
  );
}

export default CommentsSection;
