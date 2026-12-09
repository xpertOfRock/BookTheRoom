import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Flex, HStack, Icon, Skeleton, Stack, Text } from "@chakra-ui/react";
import { FaArrowRight, FaCommentDots, FaHome, FaHotel, FaStar } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import EmptyState from "../ui/EmptyState";
import { ProfilePager, ProfileToolbar } from "./ProfileListControls";

const SORT_OPTIONS = [
  { value: "date", label: "profile.reviews.sort.date" },
  { value: "rating", label: "profile.reviews.sort.rating" },
];

function ReviewCard({ comment, formatDate }) {
  const { t } = useTranslation();
  const isHotel = Boolean(comment.hotelId);
  const link = isHotel ? `/hotels/${comment.hotelId}` : `/apartments/${comment.apartmentId}`;

  return (
    <Box bg="white" borderWidth="1px" borderColor="gray.100" borderRadius="xl" p={4} _hover={{ boxShadow: "card" }}>
      <Flex justify="space-between" align="center" gap={3} mb={2}>
        <HStack spacing={2} color="gray.500" fontSize="sm">
          <Icon as={isHotel ? FaHotel : FaHome} />
          <Text>{isHotel ? t("profile.reviews.hotel") : t("profile.reviews.apartment")}</Text>
          <Text>·</Text>
          <Text>{formatDate(comment.createdAt)}</Text>
        </HStack>
        {/* Review scores use a 1–10 scale (10 stars in the review form). */}
        {comment.userScore > 0 && (
          <HStack spacing={1} px={2} py={0.5} borderRadius="md" bg="accent.50" aria-label={t("comments.form.scoreOf", { score: comment.userScore })}>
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
        {isHotel ? t("profile.reviews.openHotel") : t("profile.reviews.openApartment")}
      </Button>
    </Box>
  );
}

function UserComments({ commentFilter, setCommentFilter, comments, loading, formatDate }) {
  const { t } = useTranslation();
  return (
  <Box>
    <ProfileToolbar
      filter={commentFilter}
      setFilter={setCommentFilter}
      sortOptions={SORT_OPTIONS.map((o) => ({ ...o, label: t(o.label) }))}
      searchPlaceholder={t("profile.reviews.search")}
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
          title={t("profile.reviews.noneMatch")}
          actionLabel={t("listing.clearSearch")}
          onAction={() => setCommentFilter((f) => ({ ...f, search: "", page: 1 }))}
        />
      ) : (
        <EmptyState
          icon={FaCommentDots}
          title={t("profile.reviews.none")}
          description={t("profile.reviews.noneText")}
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
}

export default UserComments;
