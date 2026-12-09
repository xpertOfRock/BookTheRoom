import { useEffect, useState } from "react";
import { Link as RouterLink, useLocation, useNavigate, useParams } from "react-router-dom";
import useTranslatedTexts from "../../hooks/useTranslatedTexts";
import TranslationNote from "../../components/ui/TranslationNote";
import Lightbox from "yet-another-react-lightbox";
import "yet-another-react-lightbox/styles.css";
import {
  Avatar,
  Box,
  Button,
  Divider,
  Flex,
  Grid,
  Heading,
  HStack,
  Icon,
  Link,
  SimpleGrid,
  Skeleton,
  SkeletonText,
  Stack,
  Text,
  useToast,
} from "@chakra-ui/react";
import {
  FaArrowLeft,
  FaCommentDots,
  FaEnvelope,
  FaInstagram,
  FaMapMarkerAlt,
  FaPen,
  FaPhone,
  FaTelegramPlane,
  FaTrash,
} from "react-icons/fa";
import { deleteApartment, fetchApartment } from "../../services/apartments";
import { postComment } from "../../services/comments";
import { fetchChatByApartmentId, postChat } from "../../services/chats";
import { getCurrentUserId, isAuthorized } from "../../services/auth";
import PhotoGallery from "../../components/ui/PhotoGallery";
import EmptyState from "../../components/ui/EmptyState";
import CommentsSection from "../../components/shared/CommentsSection";
import ChatList from "../../components/chat/ChatList";
import ConfirmDialog from "../../components/admin/ConfirmDialog";
import { scoreLabel } from "../../components/comment/scoreLabels";
import { useTranslation } from "react-i18next";
import { localizeAddress } from "../../i18n/names";
import { serviceInfo } from "../../constants/hotelServices";

const handleUrl = (kind, handle) => {
  const name = handle.replace(/^@/, "");
  if (/^https?:\/\//.test(handle)) return handle;
  return kind === "telegram" ? `https://t.me/${name}` : `https://instagram.com/${name}`;
};

function ApartmentDetails() {
  const { t } = useTranslation();
  const { id } = useParams();
  const navigate = useNavigate();
  const location = useLocation();
  const toast = useToast();
  const currentUserId = getCurrentUserId();
  const authorized = isAuthorized();

  const [apartment, setApartment] = useState(null);
  const [loading, setLoading] = useState(true);
  const [lightboxIndex, setLightboxIndex] = useState(-1);
  const [openingChat, setOpeningChat] = useState(false);
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [deleting, setDeleting] = useState(false);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    fetchApartment(id)
      .then((data) => !cancelled && setApartment(data || null))
      .finally(() => !cancelled && setLoading(false));
    return () => {
      cancelled = true;
    };
  }, [id]);

  // Opens the existing conversation with the host or starts a new one.
  const messageHost = async () => {
    setOpeningChat(true);
    try {
      const existing = await fetchChatByApartmentId(id);
      if (existing?.id) {
        navigate(`/apartments/${id}/chats/${existing.id}`);
        return;
      }
      const result = await postChat({ userIds: [currentUserId, apartment.ownerId], apartmentId: id });
      if (result?.status === 200 && result.data?.id) {
        navigate(`/apartments/${id}/chats/${result.data.id}`);
      } else {
        toast({ title: t("apartments.chatFailed"), description: t("common.pleaseTryAgain"), status: "error" });
      }
    } finally {
      setOpeningChat(false);
    }
  };

  const confirmDelete = async () => {
    setDeleting(true);
    const status = await deleteApartment(id);
    setDeleting(false);
    if (status === 200) {
      toast({ title: t("apartments.deleted"), status: "success", duration: 3000 });
      navigate("/profile?tab=apartments", { replace: true });
    } else {
      toast({ title: t("apartments.deleteFailed"), description: t("common.pleaseTryAgain"), status: "error" });
    }
  };

  // Errors propagate to the review form, which shows them (they used to be swallowed here).
  const addComment = async (payload) => {
    await postComment(payload);
    setApartment(await fetchApartment(id));
  };

  const texts = useTranslatedTexts(apartment ? `apartment/${apartment.id}` : null, { name: apartment?.title, description: apartment?.description });

  if (loading) {
    return (
      <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={8}>
        <Skeleton h="40px" w="45%" mb={6} />
        <Grid templateColumns={{ base: "minmax(0, 1fr)", lg: "repeat(2, minmax(0, 1fr))" }} gap={8}>
          <Skeleton h="432px" borderRadius="card" />
          <SkeletonText noOfLines={8} spacing={4} />
        </Grid>
      </Box>
    );
  }

  if (!apartment) {
    return (
      <Box maxW="xl" mx="auto" py={20} px={4}>
        <EmptyState
          title={t("apartments.notFound")}
          description={t("apartments.notFoundText")}
          actionLabel={t("home.browseApartments")}
          actionTo="/apartments"
        />
      </Box>
    );
  }

  const isOwner = apartment.ownerId === currentUserId;
  const images = (apartment.images ?? []).filter(Boolean);
  const contacts = [
    { icon: FaEnvelope, value: apartment.email, href: `mailto:${apartment.email}` },
    { icon: FaPhone, value: apartment.phoneNumber, href: `tel:${apartment.phoneNumber}` },
    apartment.telegram && { icon: FaTelegramPlane, value: apartment.telegram, href: handleUrl("telegram", apartment.telegram) },
    apartment.instagram && { icon: FaInstagram, value: apartment.instagram, href: handleUrl("instagram", apartment.instagram) },
  ].filter((c) => c && c.value);

  return (
    <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={8}>
      <Button as={RouterLink} to="/apartments" variant="ghost" size="sm" leftIcon={<FaArrowLeft />} mb={3} ml={-3}>
        {t("apartments.all")}
      </Button>

      <Flex mb={8} direction={{ base: "column", md: "row" }} justify="space-between" align={{ md: "flex-end" }} gap={4}>
        <Box minW={0}>
          <Heading size="2xl" noOfLines={2}>
            {texts.name}
          </Heading>
          <HStack mt={2} spacing={1.5} color="gray.500">
            <Icon as={FaMapMarkerAlt} />
            <Text>{localizeAddress(apartment.address)}</Text>
          </HStack>
        </Box>
        <Text flexShrink={0} textAlign={{ md: "right" }}>
          <Text as="span" fontSize="3xl" fontWeight="bold" color="brand.700">
            ${apartment.price}
          </Text>{" "}
          <Text as="span" color="gray.500">
            {t("listing.perNight")}
          </Text>
        </Text>
      </Flex>

      <Grid templateColumns={{ base: "minmax(0, 1fr)", lg: "minmax(0, 3fr) minmax(0, 2fr)" }} gap={8} alignItems="start">
        <Stack spacing={8} minW={0}>
          <PhotoGallery images={images} alt={apartment.title} onOpen={setLightboxIndex} />

          <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 5, md: 8 }}>
            <Heading size="md" mb={3}>
              {t("apartments.about")}
            </Heading>
            <Text color="gray.600" whiteSpace="pre-line">
              {texts.description}
            </Text>
            <TranslationNote texts={texts} mt={3} />

            {apartment.amenities?.length > 0 && (
              <>
                <Divider my={6} />
                <Heading size="sm" mb={3}>
                  {t("apartments.amenities")}
                </Heading>
                <SimpleGrid columns={{ base: 1, sm: 2 }} spacingX={6} spacingY={2}>
                  {apartment.amenities.map((type) => {
                    const { label, icon } = serviceInfo(type);
                    return (
                      <HStack key={type} spacing={2}>
                        <Icon as={icon} color="brand.500" flexShrink={0} />
                        <Text fontSize="sm">{label}</Text>
                      </HStack>
                    );
                  })}
                </SimpleGrid>
              </>
            )}
          </Box>

          <CommentsSection
            property={apartment}
            hasRatedComments={false}
            currentUserId={currentUserId}
            onAddComment={addComment}
            propertyType={2}
          />
        </Stack>

        {/* Host card */}
        <Stack spacing={6} position={{ lg: "sticky" }} top="88px">
          <Box bg="white" borderRadius="card" boxShadow="card" p={6}>
            <HStack spacing={3}>
              <Avatar name={apartment.owner} />
              <Box>
                <Text fontSize="xs" color="gray.500" textTransform="uppercase" letterSpacing="wider">
                  {t("apartments.hostedBy")}
                </Text>
                <Text fontWeight="bold" fontSize="lg">
                  {apartment.owner}
                  {isOwner && (
                    <Text as="span" fontSize="sm" fontWeight="normal" color="gray.500">
                      {" "}
                      {t("apartments.you")}
                    </Text>
                  )}
                </Text>
              </Box>
            </HStack>

            {apartment.userScore > 0 && (
              <Text mt={4} fontSize="sm" color="gray.600">
                {t("apartments.guestScore")} <b>{apartment.userScore.toFixed(1)}</b> / 10 · {scoreLabel(Math.round(apartment.userScore))}
              </Text>
            )}

            <Divider my={5} />

            <Stack spacing={3}>
              {contacts.map((c) => (
                <HStack key={c.value} spacing={3} fontSize="sm">
                  <Icon as={c.icon} color="brand.400" />
                  <Link href={c.href} isExternal={c.href.startsWith("http")} color="gray.700" wordBreak="break-all">
                    {c.value}
                  </Link>
                </HStack>
              ))}
            </Stack>

            <Box mt={6}>
              {isOwner ? (
                <HStack spacing={3}>
                  <Button as={RouterLink} to={`/apartments/${id}/update`} leftIcon={<FaPen />} flex="1">
                    {t("common.edit")}
                  </Button>
                  <Button leftIcon={<FaTrash />} variant="outline" colorScheme="red" onClick={() => setDeleteOpen(true)}>
                    {t("common.delete")}
                  </Button>
                </HStack>
              ) : authorized ? (
                <Button w="full" size="lg" colorScheme="accent" leftIcon={<FaCommentDots />} onClick={messageHost} isLoading={openingChat}>
                  {t("apartments.messageHost")}
                </Button>
              ) : (
                <Button as={RouterLink} to="/login" state={{ from: location.pathname }} w="full" size="lg" variant="outline">
                  {t("apartments.loginToMessage")}
                </Button>
              )}
              {!isOwner && (
                <Text fontSize="xs" color="gray.400" textAlign="center" mt={2}>
                  {t("apartments.askHint")}
                </Text>
              )}
            </Box>
          </Box>

          {isOwner && authorized && <ChatList chats={apartment.chats || []} />}
        </Stack>
      </Grid>

      <Lightbox
        open={lightboxIndex >= 0}
        close={() => setLightboxIndex(-1)}
        slides={images.map((src) => ({ src }))}
        index={Math.max(lightboxIndex, 0)}
      />

      <ConfirmDialog
        isOpen={deleteOpen}
        onClose={() => setDeleteOpen(false)}
        onConfirm={confirmDelete}
        isLoading={deleting}
        title={t("apartments.deleteTitle", { title: apartment.title })}
        confirmLabel={t("apartments.deleteConfirm")}
      >
        {t("apartments.deleteText")}
      </ConfirmDialog>
    </Box>
  );
}

export default ApartmentDetails;
