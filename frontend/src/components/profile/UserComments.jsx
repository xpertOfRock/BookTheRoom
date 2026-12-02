import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Flex, HStack, Icon, Skeleton, Stack, Text } from "@chakra-ui/react";
import { FaArrowRight, FaCommentDots, FaHome, FaHotel, FaStar } from "react-icons/fa";
import EmptyState from "../ui/EmptyState";
import { ProfilePager, ProfileToolbar } from "./ProfileListControls";

const SORT_OPTIONS = [
  { value: "date", label: "Date" },
  { value: "rating", label: "Rating" },
];

function ReviewCard({ comment, formatDate }) {
  const isHotel = Boolean(comment.hotelId);
  const link = isHotel ? `/hotels/${comment.hotelId}` : `/apartments/${comment.apartmentId}`;

  return (
    <Box bg="white" borderWidth="1px" borderColor="gray.100" borderRadius="xl" p={4} _hover={{ boxShadow: "card" }}>
      <Flex justify="space-between" align="center" gap={3} mb={2}>
        <HStack spacing={2} color="gray.500" fontSize="sm">
          <Icon as={isHotel ? FaHotel : FaHome} />
          <Text>{isHotel ? "Hotel review" : "Apartment review"}</Text>
          <Text>·</Text>
          <Text>{formatDate(comment.createdAt)}</Text>
        </HStack>
        {/* Review scores use a 1–10 scale (10 stars in the review form). */}
        {comment.userScore > 0 && (
          <HStack spacing={1} px={2} py={0.5} borderRadius="md" bg="accent.50" aria-label={`${comment.userScore} of 10`}>
            <Icon as={FaStar} boxSize={3.5} color="accent.400" />
            <Text fontSize="sm" fontWeight="bold" color="accent.700">
              {comment.userScore}/10
            </Text>
          </HStack>
        )}
      </Flex>
      <Text whiteSpace="pre-wrap" noOfLines={4}>
        {comment.description}
      </Text>
      <Button
        as={RouterLink}
        to={link}
        size="sm"
        variant="link"
        mt={3}
        rightIcon={<FaArrowRight />}
      >
        Open {isHotel ? "hotel" : "apartment"}
      </Button>
    </Box>
  );
}

const UserComments = ({ commentFilter, setCommentFilter, comments, loading, formatDate }) => (
  <Box>
    <ProfileToolbar
      filter={commentFilter}
      setFilter={setCommentFilter}
      sortOptions={SORT_OPTIONS}
      searchPlaceholder="Search in your reviews"
    />

    {loading ? (
      <Stack spacing={3}>
        {[0, 1].map((i) => (
          <Skeleton key={i} h="120px" borderRadius="xl" />
        ))}
      </Stack>
    ) : comments.length === 0 ? (
      commentFilter.search ? (
        <EmptyState
          title="No reviews match your search"
          actionLabel="Clear search"
          onAction={() => setCommentFilter((f) => ({ ...f, search: "", page: 1 }))}
        />
      ) : (
        <EmptyState
          icon={FaCommentDots}
          title="You haven’t written any reviews yet"
          description="After a stay, share your impressions on the hotel or apartment page."
        />
      )
    ) : (
      <Stack spacing={3}>
        {comments.map((c, idx) => (
          <ReviewCard key={c.id ?? idx} comment={c} formatDate={formatDate} />
        ))}
      </Stack>
    )}

    {!loading && <ProfilePager filter={commentFilter} setFilter={setCommentFilter} itemCount={comments.length} />}
  </Box>
);

export default UserComments;
